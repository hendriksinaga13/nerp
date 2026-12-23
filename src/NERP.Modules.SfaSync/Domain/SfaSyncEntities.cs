using NERP.Domain.Shared;

namespace NERP.Modules.SfaSync.Domain;

public enum SyncEventStatus
{
    Applied,
    DuplicateIgnored,
    ConflictReview,
    RejectedPolicy,
    Resolved
}

public enum ConflictResolutionAction
{
    AcceptServerRejectClient,
    AcceptClientWithOverride,
    DiscardEvent
}

public static class AllowedOfflineCommands
{
    public const string SalesVisitCheckIn = "SALES_VISIT_CHECKIN";
    public const string OutletRegistration = "OUTLET_REGISTRATION";
    public const string DraftSalesOrder = "DRAFT_SALES_ORDER";
    public const string FieldCollectionReceipt = "FIELD_COLLECTION_RECEIPT";
    public const string ProofOfDelivery = "PROOF_OF_DELIVERY";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        SalesVisitCheckIn,
        OutletRegistration,
        DraftSalesOrder,
        FieldCollectionReceipt,
        ProofOfDelivery
    };
}

public sealed record OfflineSyncPolicy(
    Guid TenantId,
    int MaxOfflineGraceHours,
    decimal MaxOfflineOrderExposure,
    DateTimeOffset UpdatedAtUtc) : ITenantScoped;

public sealed record SyncInboxEvent(
    Guid Id,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    Guid ClientEventId,
    long LocalSequence,
    string CommandType,
    string PayloadJson,
    decimal MonetaryAmount,
    DateTimeOffset ClientCreatedAtUtc,
    DateTimeOffset ReceivedAtUtc,
    SyncEventStatus Status,
    string? StatusReason,
    string CorrelationId) : ITenantScoped;

public sealed record SyncConflictTicket(
    Guid Id,
    Guid TenantId,
    Guid InboxEventId,
    Guid DeviceId,
    string CommandType,
    string ConflictReason,
    bool IsResolved,
    ConflictResolutionAction? ResolutionAction,
    string? ResolutionReason,
    string? ResolvedBy,
    DateTimeOffset? ResolvedAtUtc,
    DateTimeOffset CreatedAtUtc) : ITenantScoped;

public sealed record DeviceSyncHealth(
    Guid TenantId,
    Guid DeviceId,
    long LastLocalSequence,
    long AppliedCount,
    long DuplicateCount,
    long PendingConflictsCount,
    DateTimeOffset LastSyncedAtUtc) : ITenantScoped;
