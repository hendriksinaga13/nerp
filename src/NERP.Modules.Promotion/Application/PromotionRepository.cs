using System.Collections.Concurrent;
using NERP.Modules.Promotion.Domain;

namespace NERP.Modules.Promotion.Application;

public interface IPromotionRepository
{
    Task SaveCampaignAsync(PromotionCampaignRecord rec, CancellationToken ct = default);
    Task<PromotionCampaignRecord?> GetCampaignByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionCampaignRecord>> ListCampaignsAsync(Guid tenantId, CancellationToken ct = default);

    Task SavePromotionAsync(PromotionHeaderRecord rec, CancellationToken ct = default);
    Task<PromotionHeaderRecord?> GetPromotionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionHeaderRecord>> ListPromotionsAsync(Guid tenantId, Guid? campaignId = null, CancellationToken ct = default);

    Task SaveVersionAsync(PromotionVersionRecord rec, CancellationToken ct = default);
    Task<PromotionVersionRecord?> GetVersionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionVersionRecord>> ListVersionsAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default);

    Task SaveRuleAsync(PromotionRuleRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionRuleRecord>> ListRulesAsync(Guid tenantId, Guid versionId, CancellationToken ct = default);

    Task SaveTargetAsync(PromotionTargetRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionTargetRecord>> ListTargetsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default);

    Task SaveBenefitAsync(PromotionBenefitRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionBenefitRecord>> ListBenefitsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default);

    Task SaveApprovalAsync(PromotionApprovalRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionApprovalRecord>> ListApprovalsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default);

    Task SaveBudgetAsync(PromotionBudgetRecord rec, CancellationToken ct = default);
    Task<PromotionBudgetRecord?> GetBudgetByPromotionIdAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default);
    Task<PromotionBudgetRecord?> GetBudgetByIdAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default);

    Task SaveUsageReservationAsync(PromotionUsageReservationRecord rec, CancellationToken ct = default);
    Task<PromotionUsageReservationRecord?> GetUsageReservationByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task<PromotionUsageReservationRecord?> GetUsageReservationByIdAsync(Guid tenantId, Guid reservationId, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionUsageReservationRecord>> ListUsageReservationsAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default);

    Task SaveEvaluationAsync(PromotionEvaluationRecord rec, CancellationToken ct = default);
    Task SaveAllocationAsync(PromotionAllocationRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionAllocationRecord>> ListAllocationsByDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct = default);

    Task SaveOfflinePackageAsync(PromotionOfflinePackageRecord rec, CancellationToken ct = default);
    Task<PromotionOfflinePackageRecord?> GetOfflinePackageByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveOfflineAssignmentAsync(PromotionOfflineAssignmentRecord rec, CancellationToken ct = default);

    Task SaveRuleCompatibilityAsync(PromotionRuleCompatibilityRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PromotionRuleCompatibilityRecord>> ListRuleCompatibilitiesAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class InMemoryPromotionRepository : IPromotionRepository
{
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionCampaignRecord> _campaigns = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionHeaderRecord> _promos = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionVersionRecord> _versions = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionRuleRecord> _rules = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionTargetRecord> _targets = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionBenefitRecord> _benefits = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionApprovalRecord> _approvals = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionBudgetRecord> _budgets = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionUsageReservationRecord> _reservations = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionEvaluationRecord> _evals = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionAllocationRecord> _allocs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionOfflinePackageRecord> _pkgs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionOfflineAssignmentRecord> _pkgAssigns = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PromotionRuleCompatibilityRecord> _compats = new();

    public Task SaveCampaignAsync(PromotionCampaignRecord rec, CancellationToken ct = default) { _campaigns[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PromotionCampaignRecord?> GetCampaignByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_campaigns.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<PromotionCampaignRecord>> ListCampaignsAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionCampaignRecord>>(_campaigns.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SavePromotionAsync(PromotionHeaderRecord rec, CancellationToken ct = default) { _promos[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PromotionHeaderRecord?> GetPromotionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_promos.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<PromotionHeaderRecord>> ListPromotionsAsync(Guid tenantId, Guid? campaignId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionHeaderRecord>>(_promos.Values.Where(x => x.TenantId == tenantId && (!campaignId.HasValue || x.CampaignId == campaignId.Value)).OrderBy(x => x.Priority).ThenBy(x => x.Code).ToList());

    public Task SaveVersionAsync(PromotionVersionRecord rec, CancellationToken ct = default) { _versions[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PromotionVersionRecord?> GetVersionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_versions.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<PromotionVersionRecord>> ListVersionsAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionVersionRecord>>(_versions.Values.Where(x => x.TenantId == tenantId && x.PromotionId == promotionId).OrderByDescending(x => x.VersionNo).ToList());

    public Task SaveRuleAsync(PromotionRuleRecord rec, CancellationToken ct = default) { _rules[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PromotionRuleRecord>> ListRulesAsync(Guid tenantId, Guid versionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionRuleRecord>>(_rules.Values.Where(x => x.TenantId == tenantId && x.VersionId == versionId).OrderBy(x => x.Priority).ToList());

    public Task SaveTargetAsync(PromotionTargetRecord rec, CancellationToken ct = default) { _targets[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PromotionTargetRecord>> ListTargetsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionTargetRecord>>(_targets.Values.Where(x => x.TenantId == tenantId && x.VersionId == versionId).ToList());

    public Task SaveBenefitAsync(PromotionBenefitRecord rec, CancellationToken ct = default) { _benefits[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PromotionBenefitRecord>> ListBenefitsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionBenefitRecord>>(_benefits.Values.Where(x => x.TenantId == tenantId && x.VersionId == versionId).ToList());

    public Task SaveApprovalAsync(PromotionApprovalRecord rec, CancellationToken ct = default) { _approvals[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PromotionApprovalRecord>> ListApprovalsAsync(Guid tenantId, Guid versionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionApprovalRecord>>(_approvals.Values.Where(x => x.TenantId == tenantId && x.VersionId == versionId).OrderBy(x => x.DecidedAtUtc).ToList());

    public Task SaveBudgetAsync(PromotionBudgetRecord rec, CancellationToken ct = default) { _budgets[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PromotionBudgetRecord?> GetBudgetByPromotionIdAsync(Guid tenantId, Guid promotionId, CancellationToken ct = default) => Task.FromResult(_budgets.Values.FirstOrDefault(x => x.TenantId == tenantId && x.PromotionId == promotionId));
    public Task<PromotionBudgetRecord?> GetBudgetByIdAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default) => Task.FromResult(_budgets.TryGetValue((tenantId, budgetId), out var r) ? r : null);

    public Task SaveUsageReservationAsync(PromotionUsageReservationRecord rec, CancellationToken ct = default) { _reservations[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PromotionUsageReservationRecord?> GetUsageReservationByIdempotencyKeyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) => Task.FromResult(_reservations.Values.FirstOrDefault(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey));
    public Task<PromotionUsageReservationRecord?> GetUsageReservationByIdAsync(Guid tenantId, Guid reservationId, CancellationToken ct = default) => Task.FromResult(_reservations.TryGetValue((tenantId, reservationId), out var r) ? r : null);
    public Task<IReadOnlyList<PromotionUsageReservationRecord>> ListUsageReservationsAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionUsageReservationRecord>>(_reservations.Values.Where(x => x.TenantId == tenantId && x.BudgetId == budgetId).ToList());

    public Task SaveEvaluationAsync(PromotionEvaluationRecord rec, CancellationToken ct = default) { _evals[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task SaveAllocationAsync(PromotionAllocationRecord rec, CancellationToken ct = default) { _allocs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PromotionAllocationRecord>> ListAllocationsByDocumentAsync(Guid tenantId, Guid documentId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionAllocationRecord>>(_allocs.Values.Where(x => x.TenantId == tenantId && x.DocumentId == documentId).OrderBy(x => x.LineNo).ToList());

    public Task SaveOfflinePackageAsync(PromotionOfflinePackageRecord rec, CancellationToken ct = default) { _pkgs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PromotionOfflinePackageRecord?> GetOfflinePackageByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_pkgs.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task SaveOfflineAssignmentAsync(PromotionOfflineAssignmentRecord rec, CancellationToken ct = default) { _pkgAssigns[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }

    public Task SaveRuleCompatibilityAsync(PromotionRuleCompatibilityRecord rec, CancellationToken ct = default) { _compats[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PromotionRuleCompatibilityRecord>> ListRuleCompatibilitiesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PromotionRuleCompatibilityRecord>>(_compats.Values.Where(x => x.TenantId == tenantId).ToList());
}
