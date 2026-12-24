using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresFinanceRepository(PostgresDocumentStore store) : IFinanceRepository
{
    private const string Mod = "finance";

    public async Task<string> NextJournalNumberAsync(Guid tenantId, Guid legalEntityId, int fiscalYear, CancellationToken ct = default)
    {
        var seq = await store.NextSequenceAsync(tenantId, $"FIN:{legalEntityId:D}:JV:{fiscalYear}", ct);
        return $"JV-{fiscalYear}-{seq:D6}";
    }

    public Task<AccountRecord?> GetAccountByCodeAsync(Guid tenantId, Guid legalEntityId, string code, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<AccountRecord>(tenantId, Mod, "account", $"{legalEntityId:D}:{code.Trim().ToUpperInvariant()}", ct);

    public Task<AccountRecord?> GetAccountByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<AccountRecord>(tenantId, Mod, "account", id.ToString("D"), ct);

    public async Task<IReadOnlyList<AccountRecord>> ListAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        (await store.ListByParentAsync<AccountRecord>(tenantId, Mod, "account", legalEntityId.ToString("D"), ct)).OrderBy(a => a.Code).ToList();

    public Task SaveAccountAsync(AccountRecord account, CancellationToken ct = default) =>
        store.UpsertAsync(
            account.TenantId,
            Mod,
            "account",
            account.Id.ToString("D"),
            account,
            naturalKey: $"{account.LegalEntityId:D}:{account.Code.Trim().ToUpperInvariant()}",
            parentId: account.LegalEntityId.ToString("D"),
            ct: ct);

    public Task SaveCostCenterAsync(CostCenterRecord costCenter, CancellationToken ct = default) =>
        store.UpsertAsync(costCenter.TenantId, Mod, "cost_center", costCenter.Id.ToString("D"), costCenter, parentId: costCenter.LegalEntityId.ToString("D"), ct: ct);

    public async Task<IReadOnlyList<CostCenterRecord>> ListCostCentersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        (await store.ListByParentAsync<CostCenterRecord>(tenantId, Mod, "cost_center", legalEntityId.ToString("D"), ct)).OrderBy(c => c.Code).ToList();

    public Task<FiscalPeriodRecord?> GetPeriodByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<FiscalPeriodRecord>(tenantId, Mod, "fiscal_period", id.ToString("D"), ct);

    public async Task<FiscalPeriodRecord?> FindPeriodForDateAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset postingDateUtc, CancellationToken ct = default)
    {
        var periods = await store.ListByParentAsync<FiscalPeriodRecord>(tenantId, Mod, "fiscal_period", legalEntityId.ToString("D"), ct);
        return periods.FirstOrDefault(p => postingDateUtc >= p.StartDateUtc && postingDateUtc <= p.EndDateUtc);
    }

    public async Task<IReadOnlyList<FiscalPeriodRecord>> ListPeriodsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        (await store.ListByParentAsync<FiscalPeriodRecord>(tenantId, Mod, "fiscal_period", legalEntityId.ToString("D"), ct)).OrderBy(p => p.StartDateUtc).ToList();

    public Task SavePeriodAsync(FiscalPeriodRecord period, CancellationToken ct = default) =>
        store.UpsertAsync(period.TenantId, Mod, "fiscal_period", period.Id.ToString("D"), period, parentId: period.LegalEntityId.ToString("D"), ct: ct);

    public Task<JournalEntryRecord?> GetJournalByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<JournalEntryRecord>(tenantId, Mod, "journal", id.ToString("D"), ct);

    public Task<JournalEntryRecord?> GetJournalByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<JournalEntryRecord>(tenantId, Mod, "journal", idempotencyKey, ct);

    public async Task<JournalEntryRecord?> GetReversalForJournalAsync(Guid tenantId, Guid legalEntityId, Guid originalJournalId, CancellationToken ct = default)
    {
        var journals = await store.ListByParentAsync<JournalEntryRecord>(tenantId, Mod, "journal", legalEntityId.ToString("D"), ct);
        return journals.FirstOrDefault(j => j.ReversesJournalId == originalJournalId);
    }

    public Task AppendJournalAsync(JournalEntryRecord entry, CancellationToken ct = default) =>
        store.InsertAppendOnlyAsync(
            entry.TenantId,
            Mod,
            "journal",
            entry.Id.ToString("D"),
            entry,
            duplicateMessage: "Posted GL journals are append-only.",
            naturalKey: entry.IdempotencyKey,
            parentId: entry.LegalEntityId.ToString("D"),
            ct: ct);

    public async Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        (await store.ListByParentAsync<JournalEntryRecord>(tenantId, Mod, "journal", legalEntityId.ToString("D"), ct)).OrderBy(j => j.PostingDateUtc).ToList();

    public Task<CashBankAccountRecord?> GetCashBankByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<CashBankAccountRecord>(tenantId, Mod, "cash_bank", id.ToString("D"), ct);

    public Task SaveCashBankAsync(CashBankAccountRecord account, CancellationToken ct = default) =>
        store.UpsertAsync(account.TenantId, Mod, "cash_bank", account.Id.ToString("D"), account, parentId: account.LegalEntityId.ToString("D"), ct: ct);

    public Task<SubledgerDocumentRecord?> GetSubledgerDocByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default) =>
        store.GetByIdAsync<SubledgerDocumentRecord>(tenantId, Mod, "subledger_doc", id.ToString("D"), ct);

    public Task<SubledgerDocumentRecord?> GetSubledgerDocByJournalIdAsync(Guid tenantId, Guid journalEntryId, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<SubledgerDocumentRecord>(tenantId, Mod, "subledger_doc", $"jv:{journalEntryId:D}", ct);

    public async Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsAsync(Guid tenantId, Guid legalEntityId, SubledgerKind kind, Guid? controlAccountId = null, CancellationToken ct = default)
    {
        var docs = await store.ListByParentAsync<SubledgerDocumentRecord>(tenantId, Mod, "subledger_doc", legalEntityId.ToString("D"), ct);
        return docs.Where(d => d.Kind == kind && (!controlAccountId.HasValue || d.ControlAccountId == controlAccountId.Value)).ToList();
    }

    public async Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsByPartyAsync(Guid tenantId, SubledgerKind kind, Guid partyId, CancellationToken ct = default)
    {
        var docs = await store.ListAsync<SubledgerDocumentRecord>(tenantId, Mod, "subledger_doc", ct);
        return docs.Where(d => d.Kind == kind && d.PartyId == partyId).ToList();
    }

    public Task SaveSubledgerDocAsync(SubledgerDocumentRecord doc, CancellationToken ct = default) =>
        store.UpsertAsync(
            doc.TenantId,
            Mod,
            "subledger_doc",
            doc.Id.ToString("D"),
            doc,
            naturalKey: $"jv:{doc.JournalEntryId:D}",
            parentId: doc.LegalEntityId.ToString("D"),
            ct: ct);

    public Task<SubledgerSettlementRecord?> GetSettlementByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default) =>
        store.GetByNaturalKeyAsync<SubledgerSettlementRecord>(tenantId, Mod, "subledger_settlement", idempotencyKey, ct);

    public Task SaveSettlementAsync(SubledgerSettlementRecord settlement, CancellationToken ct = default) =>
        store.UpsertAsync(settlement.TenantId, Mod, "subledger_settlement", settlement.Id.ToString("D"), settlement, naturalKey: settlement.IdempotencyKey, ct: ct);
}
