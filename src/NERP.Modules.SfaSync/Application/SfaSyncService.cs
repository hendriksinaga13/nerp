using System.Collections.Concurrent;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.SfaSync.Domain;

namespace NERP.Modules.SfaSync.Application;

public interface ISfaSyncRepository
{
    Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default);
    Task SavePolicyAsync(OfflineSyncPolicy policy, CancellationToken ct = default);

    Task<SyncInboxEvent?> GetInboxEventByClientIdAsync(Guid tenantId, Guid deviceId, Guid clientEventId, CancellationToken ct = default);
    Task<SyncInboxEvent?> GetInboxEventByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SyncInboxEvent>> ListInboxEventsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveInboxEventAsync(SyncInboxEvent ev, CancellationToken ct = default);

    Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default);
    Task<int> CountOpenConflictsByDeviceAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default);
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
    private const int MaxAllowedGraceHours = 8760; // 1 year cap prevents TimeSpan.FromHours overflow
    private static readonly TimeSpan MaxFutureClockSkew = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim[] _tenantStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _ticketStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private SemaphoreSlim GetTenantLock(Guid tenantId) =>
        _tenantStripes[(int)((uint)tenantId.GetHashCode() % (uint)_tenantStripes.Length)];

    private SemaphoreSlim GetTicketLock(Guid tenantId, Guid ticketId) =>
        _ticketStripes[(int)((uint)HashCode.Combine(tenantId, ticketId) % (uint)_ticketStripes.Length)];

    public Task<OfflineSyncPolicy> GetPolicyAsync(Guid tenantId, CancellationToken ct = default) =>
        repository.GetPolicyAsync(tenantId, ct);

    public Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid ticketId, CancellationToken ct = default) =>
        tenantId == Guid.Empty || ticketId == Guid.Empty
            ? Task.FromResult<SyncConflictTicket?>(null)
            : repository.GetConflictByIdAsync(tenantId, ticketId, ct);

    public async Task<Result<OfflineSyncPolicy>> SetPolicyAsync(Guid tenantId, int maxOfflineGraceHours, decimal maxOfflineOrderExposure, CancellationToken ct = default)
    {
        if (maxOfflineGraceHours <= 0 || maxOfflineGraceHours > MaxAllowedGraceHours || maxOfflineOrderExposure < 0m)
        {
            return Result<OfflineSyncPolicy>.Failure(
                "SFA_INVALID_POLICY",
                $"Grace hours must be between 1 and {MaxAllowedGraceHours}, and max exposure must be >= 0.");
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
        if (rawEvents is null || rawEvents.Count == 0)
        {
            return new SyncBatchResponse(deviceId, 0, 0, 0, 0, 0, []);
        }

        var syncLock = GetTenantLock(tenantId);
        await syncLock.WaitAsync(ct);
        try
        {
            var policy = await repository.GetPolicyAsync(tenantId, ct);
            var boundedGraceHours = Math.Clamp(policy.MaxOfflineGraceHours, 1, MaxAllowedGraceHours);
            var graceWindow = TimeSpan.FromHours(boundedGraceHours);
            var now = clock.UtcNow;
            var graceCutoff = now - graceWindow;

            var health = await repository.GetDeviceHealthAsync(tenantId, deviceId, ct)
                ?? new DeviceSyncHealth(tenantId, deviceId, 0, 0, 0, 0, now);

            var existingInbox = await repository.ListInboxEventsAsync(tenantId, ct);

            // Track cumulative offline monetary exposure for this device within the active grace window
            var cumulativeDeviceExposure = existingInbox
                .Where(e => e.DeviceId == deviceId
                            && e.Status == SyncEventStatus.Applied
                            && e.ReceivedAtUtc >= graceCutoff
                            && e.MonetaryAmount > 0m)
                .Sum(e => e.MonetaryAmount);

            // Track server-side aggregate versions across all applied events in tenant for Non-LWW conflict detection
            var aggregateVersions = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var ev in existingInbox.Where(e => e.Status == SyncEventStatus.Applied))
            {
                if (TryExtractAggregateVersion(ev.PayloadJson, out var aggId, out var expectedVer))
                {
                    var nextVer = expectedVer + 1;
                    if (!aggregateVersions.TryGetValue(aggId, out var cur) || nextVer > cur)
                    {
                        aggregateVersions[aggId] = nextVer;
                    }
                }
            }

            // Sort deterministically by LocalSequence ascending to handle reordered offline retries
            var ordered = rawEvents
                .Where(e => e is not null)
                .OrderBy(e => e.LocalSequence)
                .ToList();

            var outcomes = new List<SyncEventOutcome>();
            int applied = 0, duplicates = 0, conflicts = 0, rejected = 0;

            var nullCount = rawEvents.Count - ordered.Count;
            for (var i = 0; i < nullCount; i++)
            {
                rejected++;
                outcomes.Add(new SyncEventOutcome(Guid.Empty, 0, SyncEventStatus.RejectedPolicy, "SFA_INVALID_EVENT"));
            }

            foreach (var input in ordered)
            {
                if (input.ClientEventId == Guid.Empty
                    || input.LocalSequence <= 0
                    || string.IsNullOrWhiteSpace(input.CommandType)
                    || input.MonetaryAmount < 0m)
                {
                    rejected++;
                    outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.RejectedPolicy, "SFA_INVALID_EVENT"));
                    continue;
                }

                // 1. Strict Inbox Deduplication by (tenant_id, device_id, client_event_id)
                var existing = await repository.GetInboxEventByClientIdAsync(tenantId, deviceId, input.ClientEventId, ct);
                if (existing is not null)
                {
                    duplicates++;
                    outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.DuplicateIgnored, "Already processed in inbox."));
                    continue;
                }

                var normalizedCmd = input.CommandType.Trim().ToUpperInvariant();
                var safePayload = string.IsNullOrWhiteSpace(input.PayloadJson) ? "{}" : input.PayloadJson;

                // 2. ADR-012 Allowlist: reject forbidden offline operations (GL posting, final stock mutation, credit override)
                if (!AllowedOfflineCommands.All.Contains(normalizedCmd))
                {
                    rejected++;
                    var rej = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, safePayload, input.MonetaryAmount, input.ClientCreatedAtUtc, now, SyncEventStatus.RejectedPolicy, "SFA_COMMAND_FORBIDDEN_OFFLINE", correlationId);
                    await repository.SaveInboxEventAsync(rej, ct);
                    outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.RejectedPolicy, "SFA_COMMAND_FORBIDDEN_OFFLINE"));
                    continue;
                }

                // 3a. Future clock-skew tamper guard (blocks setting client timestamp in the future to bypass grace window)
                if (input.ClientCreatedAtUtc > now + MaxFutureClockSkew)
                {
                    rejected++;
                    var rej = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, safePayload, input.MonetaryAmount, input.ClientCreatedAtUtc, now, SyncEventStatus.RejectedPolicy, "SFA_CLOCK_SKEW_FUTURE", correlationId);
                    await repository.SaveInboxEventAsync(rej, ct);
                    outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.RejectedPolicy, "SFA_CLOCK_SKEW_FUTURE"));
                    continue;
                }

                // 3b. ADR-012 Grace Period check
                var age = now - input.ClientCreatedAtUtc;
                if (age > graceWindow)
                {
                    rejected++;
                    var rej = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, safePayload, input.MonetaryAmount, input.ClientCreatedAtUtc, now, SyncEventStatus.RejectedPolicy, "SFA_GRACE_PERIOD_EXCEEDED", correlationId);
                    await repository.SaveInboxEventAsync(rej, ct);
                    outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.RejectedPolicy, "SFA_GRACE_PERIOD_EXCEEDED"));
                    continue;
                }

                // 4. ADR-013 Non-LWW Conflict Detection:
                //    - Server-side aggregate expectedVersion mismatch (cannot be bypassed by client setting HasVersionConflict=false)
                //    - Explicit client HasVersionConflict flag
                //    - Single-event OR cumulative device offline monetary exposure breach (blocks split-order bypass)
                var hasAggregateVersion = TryExtractAggregateVersion(safePayload, out var aggregateId, out var expectedVersion);
                var serverVersionConflict = hasAggregateVersion
                    && aggregateVersions.TryGetValue(aggregateId, out var currentServerVersion)
                    && expectedVersion < currentServerVersion;

                string? conflictReason = null;
                if (serverVersionConflict)
                {
                    conflictReason = $"Server-side aggregate version conflict for '{aggregateId}' (expectedVersion={expectedVersion}, serverVersion={aggregateVersions[aggregateId]}); Last-Write-Wins is prohibited.";
                }
                else if (input.HasVersionConflict)
                {
                    conflictReason = "Aggregate version conflict detected; Last-Write-Wins is prohibited.";
                }
                else if (input.MonetaryAmount > policy.MaxOfflineOrderExposure)
                {
                    conflictReason = $"Offline amount {input.MonetaryAmount} exceeds max offline exposure {policy.MaxOfflineOrderExposure}.";
                }
                else if (input.MonetaryAmount > 0m && (cumulativeDeviceExposure + input.MonetaryAmount) > policy.MaxOfflineOrderExposure)
                {
                    conflictReason = $"Cumulative offline exposure {cumulativeDeviceExposure + input.MonetaryAmount} exceeds max offline exposure {policy.MaxOfflineOrderExposure}.";
                }

                if (conflictReason is not null)
                {
                    conflicts++;
                    var ev = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, safePayload, input.MonetaryAmount, input.ClientCreatedAtUtc, now, SyncEventStatus.ConflictReview, conflictReason, correlationId);
                    await repository.SaveInboxEventAsync(ev, ct);

                    var ticket = new SyncConflictTicket(Guid.NewGuid(), tenantId, ev.Id, deviceId, normalizedCmd, conflictReason, false, null, null, null, null, now);
                    await repository.SaveConflictAsync(ticket, ct);

                    outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.ConflictReview, conflictReason, ticket.Id));
                    health = health with { LastLocalSequence = Math.Max(health.LastLocalSequence, input.LocalSequence) };
                    continue;
                }

                // 5. Apply clean event
                applied++;
                var okEv = new SyncInboxEvent(Guid.NewGuid(), tenantId, userId, deviceId, input.ClientEventId, input.LocalSequence, normalizedCmd, safePayload, input.MonetaryAmount, input.ClientCreatedAtUtc, now, SyncEventStatus.Applied, null, correlationId);
                await repository.SaveInboxEventAsync(okEv, ct);
                if (input.MonetaryAmount > 0m)
                {
                    cumulativeDeviceExposure += input.MonetaryAmount;
                }

                if (hasAggregateVersion)
                {
                    aggregateVersions[aggregateId] = expectedVersion + 1;
                }

                outcomes.Add(new SyncEventOutcome(input.ClientEventId, input.LocalSequence, SyncEventStatus.Applied, null));
                health = health with { LastLocalSequence = Math.Max(health.LastLocalSequence, input.LocalSequence) };
            }

            var openConflicts = await repository.CountOpenConflictsByDeviceAsync(tenantId, deviceId, ct);
            await repository.SaveDeviceHealthAsync(health with
            {
                AppliedCount = health.AppliedCount + applied,
                DuplicateCount = health.DuplicateCount + duplicates,
                PendingConflictsCount = openConflicts,
                LastSyncedAtUtc = now
            }, ct);

            return new SyncBatchResponse(deviceId, rawEvents.Count, applied, duplicates, conflicts, rejected, outcomes);
        }
        finally
        {
            syncLock.Release();
        }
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

        var ticketLock = GetTicketLock(tenantId, ticketId);
        await ticketLock.WaitAsync(ct);
        try
        {
            var ticket = await repository.GetConflictByIdAsync(tenantId, ticketId, ct);
            if (ticket is null) return Result<SyncConflictTicket>.Failure("SFA_CONFLICT_NOT_FOUND", "Conflict ticket not found.");

            if (ticket.IsResolved)
            {
                return Result<SyncConflictTicket>.Failure("SFA_CONFLICT_ALREADY_RESOLVED", "Conflict ticket has already been resolved and cannot be overwritten.");
            }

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
                var remaining = await repository.CountOpenConflictsByDeviceAsync(tenantId, ticket.DeviceId, ct);
                await repository.SaveDeviceHealthAsync(health with { PendingConflictsCount = remaining }, ct);
            }

            return Result<SyncConflictTicket>.Success(resolved);
        }
        finally
        {
            ticketLock.Release();
        }
    }

    public Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default) =>
        repository.ListConflictsAsync(tenantId, onlyOpen, ct);

    public Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default) =>
        repository.GetDeviceHealthAsync(tenantId, deviceId, ct);

    private static bool TryExtractAggregateVersion(string? payloadJson, out string aggregateId, out long expectedVersion)
    {
        aggregateId = string.Empty;
        expectedVersion = 0;
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!TryGetPropertyCaseInsensitive(doc.RootElement, "aggregateId", out var aggProp)
                || aggProp.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            var idText = aggProp.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(idText))
            {
                return false;
            }

            if (TryGetPropertyCaseInsensitive(doc.RootElement, "expectedVersion", out var verProp)
                && verProp.ValueKind == JsonValueKind.Number
                && verProp.TryGetInt64(out var parsedVer))
            {
                aggregateId = idText;
                expectedVersion = parsedVer;
                return true;
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var prop in element.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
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

    public Task<IReadOnlyList<SyncInboxEvent>> ListInboxEventsAsync(Guid tenantId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SyncInboxEvent>>(tenantId == Guid.Empty ? [] : _inbox.Values.Where(e => e.TenantId == tenantId).ToList());

    public Task SaveInboxEventAsync(SyncInboxEvent ev, CancellationToken ct = default) { _inbox[ev.Id] = ev; return Task.CompletedTask; }

    public Task<SyncConflictTicket?> GetConflictByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _conflicts.TryGetValue(id, out var c) && c.TenantId == tenantId ? c : null);

    public Task<IReadOnlyList<SyncConflictTicket>> ListConflictsAsync(Guid tenantId, bool? onlyOpen = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SyncConflictTicket>>(tenantId == Guid.Empty ? [] : _conflicts.Values
            .Where(c => c.TenantId == tenantId && (!onlyOpen.HasValue || (onlyOpen.Value ? !c.IsResolved : c.IsResolved)))
            .ToList());

    public Task<int> CountOpenConflictsByDeviceAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty || deviceId == Guid.Empty
            ? 0
            : _conflicts.Values.Count(c => c.TenantId == tenantId && c.DeviceId == deviceId && !c.IsResolved));

    public Task SaveConflictAsync(SyncConflictTicket ticket, CancellationToken ct = default) { _conflicts[ticket.Id] = ticket; return Task.CompletedTask; }

    public Task<DeviceSyncHealth?> GetDeviceHealthAsync(Guid tenantId, Guid deviceId, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _health.TryGetValue($"{tenantId}:{deviceId}", out var h) ? h : null);

    public Task SaveDeviceHealthAsync(DeviceSyncHealth health, CancellationToken ct = default) { _health[$"{health.TenantId}:{health.DeviceId}"] = health; return Task.CompletedTask; }
}
