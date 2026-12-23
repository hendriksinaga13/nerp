using System.Collections.Concurrent;
using NERP.Domain.Shared;
using NERP.Modules.SfaSync.Domain;

namespace NERP.Modules.SfaSync.Application;

public interface ISfaSyncRepository
{
    Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default);
    Task SavePolicyAsync(OfflineSyncPolicy policy, CancellationToken ct = default);

    Task<SyncInboxEvent?> GetInboxEventByClientIdAsync(Guid tenantId, Guid deviceId, Guid clientEventId, CancellationToken ct = default);
    Task<SyncInboxEvent?> GetInboxEventByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveInboxEventAsync(SyncInboxEvent ev, CancellationToken ct = default);

    Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default);
    Task SaveConflictAsync(SyncConflictTicket ticket, CancellationToken ct = default);

    Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default);
    Task SaveDeviceHealthAsync(DeviceSyncHealth health, CancellationToken ct = default);
}

public sealed record IncomingSyncEventInput(
    Guid ClientEventId,
    long LocalSequence,
    string CommandType,
    string PayloadJson,
    decimal MonetaryAmount,
    DateTimeOffset ClientCreatedAtUtc,
    bool HasVersionConflict = false);

public sealed record SyncEventOutcome(Guid ClientEventId, long LocalSequence, SyncEventStatus Status, string? Reason, Guid? ConflictTicketId = null);

public sealed record SyncBatchResponse(
    Guid DeviceId,
    int TotalReceived,
    int AppliedCount,
    int DuplicateCount,
    int ConflictCount,
    int RejectedCount,
    IReadOnlyList<SyncEventOutcome> Outcomes);

public sealed class SfaSyncService(ISfaSyncRepository repository, IClock clock)
{
    public Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default) =>
        repository.GetPolicyAsync(tenantId, ct);

    public async Task<Result<OfflineSyncPolicy>> SetPolicyAsync(Guid tenantId, int maxOfflineGraceHours, decimal maxOfflineOrderExposure, CancellationToken ct = default)
    {
        if (maxOfflineGraceHours <= 0 || maxOfflineOrderExposure < 0m)
        {
            return Result<OfflineSyncPolicy>.Failure("SFA_INVALID_POLICY", "Grace hours must be > 0 and max exposure >= 0.");
        }

        var policy = new OfflineSyncPolicy(tenantId, maxOfflineGraceHours, maxOfflineOrderExposure, clock.UtcNow);
        await repository.SavePolicyAsync(policy, ct);
        return Result<OfflineSyncPolicy>.Success(policy);
    }

    public async Task<SyncBatchResponse> ProcessSyncBatchAsync(
        Guid tenantId,
        Guid userId,
        Guid deviceId,
        IReadOnlyList<IncomingSyncEventInput> rawEvents,
        string correlationId,
        CancellationToken ct = default)
    {
        var policy = await repository.GetPolicyAsync(tenantId, ct);
        var health = await repository.GetDeviceHealthAsync(tenantId, deviceId, ct)
            ?? new DeviceSyncHealth(tenantId, deviceId, 0, 0, 0, 0, clock.UtcNow);

        // Sort deterministically by LocalSequence ascending to handle reordered offline retries
        var ordered = rawEvents.OrderBy(e => e.LocalSequence).ToList();
        var outcomes = new List<SyncEventOutcome>();
        int applied = 0, duplicates = 0, conflicts = 0, rejected = 0;

        foreach (var input in ordered)
        {
            // 1. Strict Inbox Deduplication by (tenant_id, device_id, client_event_id)
            var existing = await repository.GetInboxEventByClientIdAsync(tenantId, deviceId, input.ClientEventId, ct);
            if (existing is not null)
            {
                duplicates++;
                outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.DuplicateIgnored, "Already processed in inbox."));
                continue;
            }

            var normalizedCmd = input.CommandType.Trim().ToUpperInvariant();

            // 2. ADR-012 Allowlist: reject forbidden offline operations (GL posting, final stock mutation, credit override)
            if (!AllowedOfflineCommands.All.Contains(normalizedCmd))
            {
                rejected++;
                var rej = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, input.PayloadJson, input.MonetaryAmount, input.ClientCreatedAtUtc, clock.UtcNow, SyncEventStatus.RejectedPolicy, "SFA_COMMAND_FORBIDDEN_OFFLINE", correlationId);
                await repository.SaveInboxEventAsync(rej, ct);
                outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.RejectedPolicy, "SFA_COMMAND_FORBIDDEN_OFFLINE"));
                continue;
            }

            // 3. ADR-012 Grace Period check
            var age = clock.UtcNow - input.ClientCreatedAtUtc;
            if (age > TimeSpan.FromHours(policy.MaxOfflineGraceHours))
            {
                rejected++;
                var rej = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, input.PayloadJson, input.MonetaryAmount, input.ClientCreatedAtUtc, clock.UtcNow, SyncEventStatus.RejectedPolicy, "SFA_GRACE_PERIOD_EXCEEDED", correlationId);
                await repository.SaveInboxEventAsync(rej, ct);
                outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.RejectedPolicy, "SFA_GRACE_PERIOD_EXCEEDED"));
                continue;
            }

            // 4. ADR-013 Non-LWW Conflict Detection: version conflict OR monetary exposure breach -> Operator Conflict Queue
            var conflictReason = input.HasVersionConflict
                ? "Aggregate version conflict detected; Last-Write-Wins is prohibited."
                : input.MonetaryAmount > policy.MaxOfflineOrderExposure
                    ? $"Offline amount {input.MonetaryAmount} exceeds max offline exposure {policy.MaxOfflineOrderExposure}."
                    : null;

            if (conflictReason is not null)
            {
                conflicts++;
                var ev = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, input.PayloadJson, input.MonetaryAmount, input.ClientCreatedAtUtc, clock.UtcNow, SyncEventStatus.ConflictReview, conflictReason, correlationId);
                await repository.SaveInboxEventAsync(ev, ct);

                var ticket = new SyncConflictTicket(Guid.NewGuid(), tenantId, ev.Id, deviceId, normalizedCmd, conflictReason, false, null, null, null, null, clock.UtcNow);
                await repository.SaveConflictAsync(ticket, ct);

                outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.ConflictReview, conflictReason, ticket.Id));
                health = health with { LastLocalSequence = Math.Max(health.LastLocalSequence, input.LocalSequence) };
                continue;
            }

            // 5. Apply clean event
            applied++;
            var okEv = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, input.PayloadJson, input.MonetaryAmount, input.ClientCreatedAtUtc, clock.UtcNow, SyncEventStatus.Applied, null, correlationId);
            await repository.SaveInboxEventAsync(okEv, ct);
            outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.Applied, null));
            health = health with { LastLocalSequence = Math.Max(health.LastLocalSequence, input.LocalSequence) };
        }

        var openConflicts = (await repository.ListConflictsAsync(tenantId, onlyOpen: true, ct)).Count(c => c.DeviceId == deviceId);
        await repository.SaveDeviceHealthAsync(health with
        {
            AppliedCount = health.AppliedCount + applied,
            DuplicateCount = health.DuplicateCount + duplicates,
            PendingConflictsCount = openConflicts,
            LastSyncedAtUtc = clock.UtcNow
        }, ct);

        return new SyncBatchResponse(deviceId, rawEvents.Count, applied, duplicates, conflicts, rejected, outcomes);
    }

    public async Task<Result<SyncConflictTicket>> ResolveConflictAsync(
        Guid tenantId,
        Guid ticketId,
        ConflictResolutionAction action,
        string reason,
        string resolver,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<SyncConflictTicket>.Failure("SFA_REASON_REQUIRED", "Conflict resolution reason is mandatory for audit.");
        }

        var ticket = await repository.GetConflictByIdAsync(tenantId, ticketId, ct);
        if (ticket is null) return Result<SyncConflictTicket>.Failure("SFA_CONFLICT_NOT_FOUND", "Conflict ticket not found.");

        var resolved = ticket with
        {
            IsResolved = true,
            ResolutionAction = action,
            ResolutionReason = reason.Trim(),
            ResolvedBy = resolver,
            ResolvedAtUtc = clock.UtcNow
        };
        await repository.SaveConflictAsync(resolved, ct);

        var inbox = await repository.GetInboxEventByIdAsync(tenantId, ticket.InboxEventId, ct);
        if (inbox is not null)
        {
            await repository.SaveInboxEventAsync(inbox with { Status = SyncEventStatus.Resolved, StatusReason = $"{action}: {reason.Trim()}" }, ct);
        }

        var health = await repository.GetDeviceHealthAsync(tenantId, ticket.DeviceId, ct);
        if (health is not null)
        {
            var remaining = (await repository.ListConflictsAsync(tenantId, onlyOpen: true, ct)).Count(c => c.DeviceId == ticket.DeviceId);
            await repository.SaveDeviceHealthAsync(health with { PendingConflictsCount = remaining }, ct);
        }

        return Result<SyncConflictTicket>.Success(resolved);
    }

    public Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default) =>
        repository.ListConflictsAsync(tenantId, onlyOpen, ct);

    public Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default) =>
        repository.GetDeviceHealthAsync(tenantId, deviceId, ct);
}

public sealed class InMemorySfaSyncRepository : ISfaSyncRepository
{
    private readonly ConcurrentDictionary<Guid, OfflineSyncPolicy> _policies = new();
    private readonly ConcurrentDictionary<Guid, SyncInboxEvent> _inbox = new();
    private readonly ConcurrentDictionary<Guid, SyncConflictTicket> _conflicts = new();
    private readonly ConcurrentDictionary<string, DeviceSyncHealth> _health = new();

    public Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult(_policies.GetOrAdd(tenantId, id => new OfflineSyncPolicy(id, 24, 25_000_000m, DateTimeOffset.UtcNow)));

    public Task SavePolicyAsync(OfflineSyncPolicy policy, CancellationToken ct = default) { _policies[policy.TenantId] = policy; return Task.CompletedTask; }

    public Task<SyncInboxEvent?> GetInboxEventByClientIdAsync(Guid tenantId, Guid deviceId, Guid clientEventId, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _inbox.Values.FirstOrDefault(e => e.TenantId == tenantId && e.DeviceId == deviceId && e.ClientEventId == clientEventId));

    public Task<SyncInboxEvent?> GetInboxEventByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _inbox.TryGetValue(id, out var e) && e.TenantId == tenantId ? e : null);

    public Task SaveInboxEventAsync(SyncInboxEvent ev, CancellationToken ct = default) { _inbox[ev.Id] = ev; return Task.CompletedTask; }

    public Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _conflicts.TryGetValue(id, out var c) && c.TenantId == tenantId ? c : null);

    public Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SyncConflictTicket>>(tenantId == Guid.Empty ? [] : _conflicts.Values
            .Where(c => c.TenantId == tenantId && (!onlyOpen.HasValue || (onlyOpen.Value ? !c.IsResolved : c.IsResolved)))
            .ToList());

    public Task SaveConflictAsync(SyncConflictTicket ticket, CancellationToken ct = default) { _conflicts[ticket.Id] = ticket; return Task.CompletedTask; }

    public Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _health.TryGetValue($"{tenantId}:{deviceId}", out var h) ? h : null);

    public Task SaveDeviceHealthAsync(DeviceSyncHealth health, CancellationToken ct = default) { _health[$"{health.TenantId}:{health.DeviceId}"] = health; return Task.CompletedTask; }
}
