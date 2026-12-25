using System.Collections.Concurrent;
using NERP.Modules.Pricing.Domain;

namespace NERP.Modules.Pricing.Application;

public interface IPricingRepository
{
    Task SavePriceListAsync(PricingPriceListRecord rec, CancellationToken ct = default);
    Task<PricingPriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PricingPriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default);

    Task SavePriceListVersionAsync(PricingPriceListVersionRecord rec, CancellationToken ct = default);
    Task<PricingPriceListVersionRecord?> GetPriceListVersionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PricingPriceListVersionRecord>> ListPriceListVersionsAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default);

    Task SavePriceListLineAsync(PricingPriceListLineRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PricingPriceListLineRecord>> ListPriceListLinesAsync(Guid tenantId, Guid versionId, CancellationToken ct = default);

    Task SaveAssignmentAsync(PricingAssignmentRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PricingAssignmentRecord>> ListAssignmentsAsync(Guid tenantId, Guid? priceListId = null, CancellationToken ct = default);

    Task SaveContractPriceAsync(CustomerContractPriceRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerContractPriceRecord>> ListContractPricesAsync(Guid tenantId, Guid? customerId = null, CancellationToken ct = default);

    Task SavePolicyAsync(PricingPolicyRecord rec, CancellationToken ct = default);
    Task<PricingPolicyRecord?> GetPolicyByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PricingPolicyRecord>> ListPoliciesAsync(Guid tenantId, CancellationToken ct = default);

    Task SavePolicyRuleAsync(PricingPolicyRuleRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PricingPolicyRuleRecord>> ListPolicyRulesAsync(Guid tenantId, Guid policyId, CancellationToken ct = default);

    Task SaveRoundingPolicyAsync(RoundingPolicyRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<RoundingPolicyRecord>> ListRoundingPoliciesAsync(Guid tenantId, CancellationToken ct = default);

    Task SavePublicationAsync(PricingPublicationRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PricingPublicationRecord>> ListPublicationsAsync(Guid tenantId, Guid? aggregateId = null, CancellationToken ct = default);

    Task SaveEvaluationAsync(PricingEvaluationRecord rec, CancellationToken ct = default);
    Task SaveEvaluationCandidateAsync(PricingEvaluationCandidateRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PricingEvaluationCandidateRecord>> ListEvaluationCandidatesAsync(Guid tenantId, Guid evaluationId, CancellationToken ct = default);

    Task SaveOfflinePackageAsync(OfflineRulePackageRecord rec, CancellationToken ct = default);
    Task<OfflineRulePackageRecord?> GetOfflinePackageByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveOfflinePackageAssignmentAsync(OfflinePackageAssignmentRecord rec, CancellationToken ct = default);
    Task SaveRuleCompatibilityAsync(PricingRuleCompatibilityRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<PricingRuleCompatibilityRecord>> ListRuleCompatibilitiesAsync(Guid tenantId, CancellationToken ct = default);
}

public sealed class InMemoryPricingRepository : IPricingRepository
{
    private readonly ConcurrentDictionary<(Guid, Guid), PricingPriceListRecord> _lists = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingPriceListVersionRecord> _vers = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingPriceListLineRecord> _lines = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingAssignmentRecord> _assigns = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerContractPriceRecord> _contracts = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingPolicyRecord> _policies = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingPolicyRuleRecord> _rules = new();
    private readonly ConcurrentDictionary<(Guid, Guid), RoundingPolicyRecord> _roundings = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingPublicationRecord> _pubs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingEvaluationRecord> _evals = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingEvaluationCandidateRecord> _cands = new();
    private readonly ConcurrentDictionary<(Guid, Guid), OfflineRulePackageRecord> _pkgs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), OfflinePackageAssignmentRecord> _pkgAssigns = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PricingRuleCompatibilityRecord> _compats = new();

    public Task SavePriceListAsync(PricingPriceListRecord rec, CancellationToken ct = default) { _lists[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PricingPriceListRecord?> GetPriceListByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_lists.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<PricingPriceListRecord>> ListPriceListsAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingPriceListRecord>>(_lists.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.Code).ToList());

    public Task SavePriceListVersionAsync(PricingPriceListVersionRecord rec, CancellationToken ct = default) { _vers[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PricingPriceListVersionRecord?> GetPriceListVersionByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_vers.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<PricingPriceListVersionRecord>> ListPriceListVersionsAsync(Guid tenantId, Guid priceListId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingPriceListVersionRecord>>(_vers.Values.Where(x => x.TenantId == tenantId && x.PriceListId == priceListId).OrderByDescending(x => x.VersionNo).ToList());

    public Task SavePriceListLineAsync(PricingPriceListLineRecord rec, CancellationToken ct = default) { _lines[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PricingPriceListLineRecord>> ListPriceListLinesAsync(Guid tenantId, Guid versionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingPriceListLineRecord>>(_lines.Values.Where(x => x.TenantId == tenantId && x.VersionId == versionId).ToList());

    public Task SaveAssignmentAsync(PricingAssignmentRecord rec, CancellationToken ct = default) { _assigns[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PricingAssignmentRecord>> ListAssignmentsAsync(Guid tenantId, Guid? priceListId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingAssignmentRecord>>(_assigns.Values.Where(x => x.TenantId == tenantId && (!priceListId.HasValue || x.PriceListId == priceListId.Value)).ToList());

    public Task SaveContractPriceAsync(CustomerContractPriceRecord rec, CancellationToken ct = default) { _contracts[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerContractPriceRecord>> ListContractPricesAsync(Guid tenantId, Guid? customerId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerContractPriceRecord>>(_contracts.Values.Where(x => x.TenantId == tenantId && (!customerId.HasValue || x.CustomerId == customerId.Value)).ToList());

    public Task SavePolicyAsync(PricingPolicyRecord rec, CancellationToken ct = default) { _policies[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<PricingPolicyRecord?> GetPolicyByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_policies.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<PricingPolicyRecord>> ListPoliciesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingPolicyRecord>>(_policies.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.VersionNo).ToList());

    public Task SavePolicyRuleAsync(PricingPolicyRuleRecord rec, CancellationToken ct = default) { _rules[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PricingPolicyRuleRecord>> ListPolicyRulesAsync(Guid tenantId, Guid policyId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingPolicyRuleRecord>>(_rules.Values.Where(x => x.TenantId == tenantId && x.PolicyId == policyId).OrderByDescending(x => x.Priority).ToList());

    public Task SaveRoundingPolicyAsync(RoundingPolicyRecord rec, CancellationToken ct = default) { _roundings[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<RoundingPolicyRecord>> ListRoundingPoliciesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<RoundingPolicyRecord>>(_roundings.Values.Where(x => x.TenantId == tenantId).ToList());

    public Task SavePublicationAsync(PricingPublicationRecord rec, CancellationToken ct = default) { _pubs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PricingPublicationRecord>> ListPublicationsAsync(Guid tenantId, Guid? aggregateId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingPublicationRecord>>(_pubs.Values.Where(x => x.TenantId == tenantId && (!aggregateId.HasValue || x.AggregateId == aggregateId.Value)).OrderByDescending(x => x.PublishedAtUtc).ToList());

    public Task SaveEvaluationAsync(PricingEvaluationRecord rec, CancellationToken ct = default) { _evals[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task SaveEvaluationCandidateAsync(PricingEvaluationCandidateRecord rec, CancellationToken ct = default) { _cands[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PricingEvaluationCandidateRecord>> ListEvaluationCandidatesAsync(Guid tenantId, Guid evaluationId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingEvaluationCandidateRecord>>(_cands.Values.Where(x => x.TenantId == tenantId && x.EvaluationId == evaluationId).ToList());

    public Task SaveOfflinePackageAsync(OfflineRulePackageRecord rec, CancellationToken ct = default) { _pkgs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<OfflineRulePackageRecord?> GetOfflinePackageByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_pkgs.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task SaveOfflinePackageAssignmentAsync(OfflinePackageAssignmentRecord rec, CancellationToken ct = default) { _pkgAssigns[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task SaveRuleCompatibilityAsync(PricingRuleCompatibilityRecord rec, CancellationToken ct = default) { _compats[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<PricingRuleCompatibilityRecord>> ListRuleCompatibilitiesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<PricingRuleCompatibilityRecord>>(_compats.Values.Where(x => x.TenantId == tenantId).ToList());
}
