using System.Collections.Concurrent;
using NERP.Modules.MasterData.Domain;

namespace NERP.Modules.MasterData.Application;

public interface ICustomerMdmRepository
{
    Task SaveCustomerTypeAsync(CustomerTypeRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerTypeRecord>> ListCustomerTypesAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveCustomerGroupAsync(CustomerGroupRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerGroupRecord>> ListCustomerGroupsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveCustomerChannelAsync(CustomerChannelRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerChannelRecord>> ListCustomerChannelsAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveClassificationTypeAsync(CustomerClassificationTypeRecord rec, CancellationToken ct = default);
    Task SaveClassificationAsync(CustomerClassificationRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerClassificationRecord>> ListClassificationsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);

    Task SaveAddressAsync(CustomerAddressRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerAddressRecord>> ListAddressesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
    Task SaveContactAsync(CustomerContactRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerContactRecord>> ListContactsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
    Task SaveContactChannelAsync(CustomerContactChannelRecord rec, CancellationToken ct = default);

    Task SaveIdentifierAsync(CustomerIdentifierRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerIdentifierRecord>> ListIdentifiersAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerIdentifierRecord>> FindIdentifiersByHashAsync(Guid tenantId, string searchHash, CancellationToken ct = default);
    Task SaveDocumentAsync(CustomerDocumentRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerDocumentRecord>> ListDocumentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
    Task SaveRelationshipAsync(CustomerRelationshipRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerRelationshipRecord>> ListRelationshipsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);

    Task SaveBranchAssignmentAsync(CustomerBranchAssignmentRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerBranchAssignmentRecord>> ListBranchAssignmentsAsync(Guid tenantId, Guid? customerId = null, Guid? branchId = null, CancellationToken ct = default);
    Task SaveSalesAssignmentAsync(CustomerSalesAssignmentRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerSalesAssignmentRecord>> ListSalesAssignmentsAsync(Guid tenantId, Guid? customerId = null, Guid? salesmanId = null, CancellationToken ct = default);
    Task SaveTerritoryAssignmentAsync(CustomerTerritoryAssignmentRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerTerritoryAssignmentRecord>> ListTerritoryAssignmentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
    Task SaveNoteAsync(CustomerNoteRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerNoteRecord>> ListNotesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);

    Task SaveStatusHistoryAsync(CustomerStatusHistoryRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid customerId, CancellationToken ct = default);
    Task SaveChangeRequestAsync(CustomerChangeRequestRecord rec, CancellationToken ct = default);
    Task<CustomerChangeRequestRecord?> GetChangeRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerChangeRequestRecord>> ListChangeRequestsAsync(Guid tenantId, string? status = null, CancellationToken ct = default);
    Task SaveMergeHistoryAsync(CustomerMergeHistoryRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerMergeHistoryRecord>> ListMergeHistoryAsync(Guid tenantId, CancellationToken ct = default);
    Task SaveImportJobAsync(CustomerImportJobRecord rec, CancellationToken ct = default);
    Task<CustomerImportJobRecord?> GetImportJobByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveImportRowAsync(CustomerImportRowRecord rec, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerImportRowRecord>> ListImportRowsAsync(Guid tenantId, Guid importJobId, CancellationToken ct = default);
}

public sealed class InMemoryCustomerMdmRepository : ICustomerMdmRepository
{
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerTypeRecord> _types = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerGroupRecord> _groups = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerChannelRecord> _channels = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerClassificationTypeRecord> _clsTypes = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerClassificationRecord> _cls = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerAddressRecord> _addrs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerContactRecord> _contacts = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerContactChannelRecord> _contactCh = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerIdentifierRecord> _ids = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerDocumentRecord> _docs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerRelationshipRecord> _rels = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerBranchAssignmentRecord> _branches = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerSalesAssignmentRecord> _sales = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerTerritoryAssignmentRecord> _terrs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerNoteRecord> _notes = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerStatusHistoryRecord> _statusHist = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerChangeRequestRecord> _changeReqs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerMergeHistoryRecord> _merges = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerImportJobRecord> _impJobs = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CustomerImportRowRecord> _impRows = new();

    public Task SaveCustomerTypeAsync(CustomerTypeRecord rec, CancellationToken ct = default) { _types[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerTypeRecord>> ListCustomerTypesAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerTypeRecord>>(_types.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToList());
    public Task SaveCustomerGroupAsync(CustomerGroupRecord rec, CancellationToken ct = default) { _groups[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerGroupRecord>> ListCustomerGroupsAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerGroupRecord>>(_groups.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToList());
    public Task SaveCustomerChannelAsync(CustomerChannelRecord rec, CancellationToken ct = default) { _channels[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerChannelRecord>> ListCustomerChannelsAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerChannelRecord>>(_channels.Values.Where(x => x.TenantId == tenantId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToList());
    public Task SaveClassificationTypeAsync(CustomerClassificationTypeRecord rec, CancellationToken ct = default) { _clsTypes[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task SaveClassificationAsync(CustomerClassificationRecord rec, CancellationToken ct = default) { _cls[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerClassificationRecord>> ListClassificationsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerClassificationRecord>>(_cls.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToList());

    public Task SaveAddressAsync(CustomerAddressRecord rec, CancellationToken ct = default) { _addrs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerAddressRecord>> ListAddressesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerAddressRecord>>(_addrs.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.IsPrimary).ToList());
    public Task SaveContactAsync(CustomerContactRecord rec, CancellationToken ct = default) { _contacts[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerContactRecord>> ListContactsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerContactRecord>>(_contacts.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.IsPrimary).ToList());
    public Task SaveContactChannelAsync(CustomerContactChannelRecord rec, CancellationToken ct = default) { _contactCh[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }

    public Task SaveIdentifierAsync(CustomerIdentifierRecord rec, CancellationToken ct = default) { _ids[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerIdentifierRecord>> ListIdentifiersAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerIdentifierRecord>>(_ids.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToList());
    public Task<IReadOnlyList<CustomerIdentifierRecord>> FindIdentifiersByHashAsync(Guid tenantId, string searchHash, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerIdentifierRecord>>(_ids.Values.Where(x => x.TenantId == tenantId && x.IdentifierSearchHash == searchHash).ToList());
    public Task SaveDocumentAsync(CustomerDocumentRecord rec, CancellationToken ct = default) { _docs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerDocumentRecord>> ListDocumentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerDocumentRecord>>(_docs.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToList());
    public Task SaveRelationshipAsync(CustomerRelationshipRecord rec, CancellationToken ct = default) { _rels[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerRelationshipRecord>> ListRelationshipsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerRelationshipRecord>>(_rels.Values.Where(x => x.TenantId == tenantId && (x.FromCustomerId == customerId || x.ToCustomerId == customerId)).ToList());

    public Task SaveBranchAssignmentAsync(CustomerBranchAssignmentRecord rec, CancellationToken ct = default) { _branches[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerBranchAssignmentRecord>> ListBranchAssignmentsAsync(Guid tenantId, Guid? customerId = null, Guid? branchId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerBranchAssignmentRecord>>(_branches.Values.Where(x => x.TenantId == tenantId && (!customerId.HasValue || x.CustomerId == customerId.Value) && (!branchId.HasValue || x.BranchId == branchId.Value)).ToList());
    public Task SaveSalesAssignmentAsync(CustomerSalesAssignmentRecord rec, CancellationToken ct = default) { _sales[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerSalesAssignmentRecord>> ListSalesAssignmentsAsync(Guid tenantId, Guid? customerId = null, Guid? salesmanId = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerSalesAssignmentRecord>>(_sales.Values.Where(x => x.TenantId == tenantId && (!customerId.HasValue || x.CustomerId == customerId.Value) && (!salesmanId.HasValue || x.SalesmanId == salesmanId.Value)).ToList());
    public Task SaveTerritoryAssignmentAsync(CustomerTerritoryAssignmentRecord rec, CancellationToken ct = default) { _terrs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerTerritoryAssignmentRecord>> ListTerritoryAssignmentsAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerTerritoryAssignmentRecord>>(_terrs.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).ToList());
    public Task SaveNoteAsync(CustomerNoteRecord rec, CancellationToken ct = default) { _notes[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerNoteRecord>> ListNotesAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerNoteRecord>>(_notes.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.CreatedAtUtc).ToList());

    public Task SaveStatusHistoryAsync(CustomerStatusHistoryRecord rec, CancellationToken ct = default) { _statusHist[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerStatusHistoryRecord>> ListStatusHistoryAsync(Guid tenantId, Guid customerId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerStatusHistoryRecord>>(_statusHist.Values.Where(x => x.TenantId == tenantId && x.CustomerId == customerId).OrderByDescending(x => x.ChangedAtUtc).ToList());
    public Task SaveChangeRequestAsync(CustomerChangeRequestRecord rec, CancellationToken ct = default) { _changeReqs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<CustomerChangeRequestRecord?> GetChangeRequestByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_changeReqs.TryGetValue((tenantId, id), out var r) ? r : null);
    public Task<IReadOnlyList<CustomerChangeRequestRecord>> ListChangeRequestsAsync(Guid tenantId, string? status = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerChangeRequestRecord>>(_changeReqs.Values.Where(x => x.TenantId == tenantId && (string.IsNullOrWhiteSpace(status) || x.Status.Equals(status, StringComparison.OrdinalIgnoreCase))).OrderByDescending(x => x.RequestedAtUtc).ToList());
    public Task SaveMergeHistoryAsync(CustomerMergeHistoryRecord rec, CancellationToken ct = default) { _merges[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerMergeHistoryRecord>> ListMergeHistoryAsync(Guid tenantId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerMergeHistoryRecord>>(_merges.Values.Where(x => x.TenantId == tenantId).OrderByDescending(x => x.MergedAtUtc).ToList());
    public Task SaveImportJobAsync(CustomerImportJobRecord rec, CancellationToken ct = default) { _impJobs[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<CustomerImportJobRecord?> GetImportJobByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) => Task.FromResult(_impJobs.TryGetValue((tenantId, id), out var j) ? j : null);
    public Task SaveImportRowAsync(CustomerImportRowRecord rec, CancellationToken ct = default) { _impRows[(rec.TenantId, rec.Id)] = rec; return Task.CompletedTask; }
    public Task<IReadOnlyList<CustomerImportRowRecord>> ListImportRowsAsync(Guid tenantId, Guid importJobId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CustomerImportRowRecord>>(_impRows.Values.Where(x => x.TenantId == tenantId && x.ImportJobId == importJobId).OrderBy(x => x.RowNumber).ToList());
}
