using System.Collections.Concurrent;
using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Domain;

namespace NERP.Modules.Finance.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated Finance repository mirroring PostgreSQL RLS & append-only GL semantics.
/// </summary>
public sealed class InMemoryFinanceRepository : IFinanceRepository
{
    private readonly ConcurrentDictionary<string, long> _sequences = new();
    private readonly ConcurrentDictionary<Guid, AccountRecord> _accounts = new();
    private readonly ConcurrentDictionary<Guid, CostCenterRecord> _costCenters = new();
    private readonly ConcurrentDictionary<Guid, FiscalPeriodRecord> _periods = new();
    private readonly ConcurrentDictionary<Guid, JournalEntryRecord> _journals = new();
    private readonly ConcurrentDictionary<Guid, CashBankAccountRecord> _cashBanks = new();
    private readonly ConcurrentDictionary<Guid, SubledgerDocumentRecord> _subledgerDocs = new();
    private readonly ConcurrentDictionary<Guid, SubledgerSettlementRecord> _settlements = new();

    public Task<string> NextJournalNumberAsync(Guid tenantId, Guid legalEntityId, int fiscalYear, CancellationToken ct = default)
    {
        var seq = _sequences.AddOrUpdate($"{tenantId}:{legalEntityId}:JV:{fiscalYear}", 1, (_, c) => c + 1);
        return Task.FromResult($"JV-{fiscalYear}-{seq:D6}");
    }

    public Task<AccountRecord?> GetAccountByCodeAsync(Guid tenantId, Guid legalEntityId, string code, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _accounts.Values.FirstOrDefault(a => a.TenantId == tenantId && a.LegalEntityId == legalEntityId && string.Equals(a.Code, code, StringComparison.OrdinalIgnoreCase)));

    public Task<AccountRecord?> GetAccountByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _accounts.TryGetValue(id, out var a) && a.TenantId == tenantId ? a : null);

    public Task<IReadOnlyList<AccountRecord>> ListAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<AccountRecord>>(tenantId == Guid.Empty ? [] : _accounts.Values.Where(a => a.TenantId == tenantId && a.LegalEntityId == legalEntityId).OrderBy(a => a.Code).ToList());

    public Task SaveAccountAsync(AccountRecord account, CancellationToken ct = default) { _accounts[account.Id] = account; return Task.CompletedTask; }

    public Task SaveCostCenterAsync(CostCenterRecord costCenter, CancellationToken ct = default) { _costCenters[costCenter.Id] = costCenter; return Task.CompletedTask; }

    public Task<IReadOnlyList<CostCenterRecord>> ListCostCentersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CostCenterRecord>>(tenantId == Guid.Empty ? [] : _costCenters.Values.Where(c => c.TenantId == tenantId && c.LegalEntityId == legalEntityId).OrderBy(c => c.Code).ToList());

    public Task<FiscalPeriodRecord?> GetPeriodByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _periods.TryGetValue(id, out var p) && p.TenantId == tenantId ? p : null);

    public Task<FiscalPeriodRecord?> FindPeriodForDateAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset postingDateUtc, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _periods.Values.FirstOrDefault(p => p.TenantId == tenantId && p.LegalEntityId == legalEntityId && postingDateUtc >= p.StartDateUtc && postingDateUtc <= p.EndDateUtc));

    public Task<IReadOnlyList<FiscalPeriodRecord>> ListPeriodsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<FiscalPeriodRecord>>(tenantId == Guid.Empty ? [] : _periods.Values.Where(p => p.TenantId == tenantId && p.LegalEntityId == legalEntityId).OrderBy(p => p.StartDateUtc).ToList());

    public Task SavePeriodAsync(FiscalPeriodRecord period, CancellationToken ct = default) { _periods[period.Id] = period; return Task.CompletedTask; }

    public Task<JournalEntryRecord?> GetJournalByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _journals.TryGetValue(id, out var j) && j.TenantId == tenantId ? j : null);

    public Task<JournalEntryRecord?> GetJournalByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _journals.Values.FirstOrDefault(j => j.TenantId == tenantId && string.Equals(j.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task<JournalEntryRecord?> GetReversalForJournalAsync(Guid tenantId, Guid legalEntityId, Guid originalJournalId, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _journals.Values.FirstOrDefault(j => j.TenantId == tenantId && j.LegalEntityId == legalEntityId && j.ReversesJournalId == originalJournalId));

    public Task AppendJournalAsync(JournalEntryRecord entry, CancellationToken ct = default)
    {
        if (!_journals.TryAdd(entry.Id, entry))
        {
            throw new InvalidOperationException("Posted GL journals are append-only.");
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<JournalEntryRecord>>(tenantId == Guid.Empty ? [] : _journals.Values.Where(j => j.TenantId == tenantId && j.LegalEntityId == legalEntityId).OrderBy(j => j.PostingDateUtc).ToList());

    public Task<CashBankAccountRecord?> GetCashBankByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _cashBanks.TryGetValue(id, out var cb) && cb.TenantId == tenantId ? cb : null);

    public Task SaveCashBankAsync(CashBankAccountRecord account, CancellationToken ct = default) { _cashBanks[account.Id] = account; return Task.CompletedTask; }

    public Task<IReadOnlyList<CashBankAccountRecord>> ListCashBankAccountsInternalAsync(Guid tenantId, Guid legalEntityId) =>
        Task.FromResult<IReadOnlyList<CashBankAccountRecord>>(tenantId == Guid.Empty ? [] : _cashBanks.Values.Where(c => c.TenantId == tenantId && c.LegalEntityId == legalEntityId).OrderBy(c => c.Code).ToList());

    public Task<SubledgerDocumentRecord?> GetSubledgerDocByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(tenantId != Guid.Empty && _subledgerDocs.TryGetValue(id, out var d) && d.TenantId == tenantId ? d : null);

    public Task<SubledgerDocumentRecord?> GetSubledgerDocByJournalIdAsync(Guid tenantId, Guid journalEntryId, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _subledgerDocs.Values.FirstOrDefault(d => d.TenantId == tenantId && d.JournalEntryId == journalEntryId));

    public Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsAsync(Guid tenantId, Guid legalEntityId, SubledgerKind kind, Guid? controlAccountId = null, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SubledgerDocumentRecord>>(tenantId == Guid.Empty ? [] : _subledgerDocs.Values
            .Where(d => d.TenantId == tenantId && d.LegalEntityId == legalEntityId && d.Kind == kind && (!controlAccountId.HasValue || d.ControlAccountId == controlAccountId.Value))
            .ToList());

    public Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsByPartyAsync(Guid tenantId, SubledgerKind kind, Guid partyId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SubledgerDocumentRecord>>(tenantId == Guid.Empty ? [] : _subledgerDocs.Values
            .Where(d => d.TenantId == tenantId && d.Kind == kind && d.PartyId == partyId)
            .ToList());

    public Task SaveSubledgerDocAsync(SubledgerDocumentRecord doc, CancellationToken ct = default) { _subledgerDocs[doc.Id] = doc; return Task.CompletedTask; }

    public Task<SubledgerSettlementRecord?> GetSettlementByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        Task.FromResult(tenantId == Guid.Empty ? null : _settlements.Values.FirstOrDefault(s => s.TenantId == tenantId && string.Equals(s.IdempotencyKey, idempotencyKey, StringComparison.Ordinal)));

    public Task SaveSettlementAsync(SubledgerSettlementRecord settlement, CancellationToken ct = default) { _settlements[settlement.Id] = settlement; return Task.CompletedTask; }
}
