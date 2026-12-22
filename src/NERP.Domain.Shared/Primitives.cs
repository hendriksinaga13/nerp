namespace NERP.Domain.Shared;

public interface IDomainEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAtUtc { get; }
    Guid TenantId { get; }
    string CorrelationId { get; }
}

public interface ITenantScoped
{
    Guid TenantId { get; }
}

public interface IAuditable
{
    DateTimeOffset CreatedAtUtc { get; }
    string CreatedBy { get; }
    DateTimeOffset? UpdatedAtUtc { get; }
    string? UpdatedBy { get; }
}

public interface IOptimisticConcurrency
{
    long Version { get; }
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public abstract class Entity
{
    public Guid Id { get; protected init; } = Guid.NewGuid();
}

public abstract class AggregateRoot : Entity, IOptimisticConcurrency
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public long Version { get; protected set; }

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        _domainEvents.Add(domainEvent);
    }

    public void ClearDomainEvents() => _domainEvents.Clear();
}
