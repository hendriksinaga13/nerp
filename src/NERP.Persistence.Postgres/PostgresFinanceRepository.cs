using Microsoft.EntityFrameworkCore;
using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for finance.* tables (Wave DB-2):
/// atomic finance.document_sequences, accounts, cost_centers, fiscal_periods,
/// append-only journal_entries + journal_lines (enforced by DB trigger & least-privilege GRANT),
/// cash_bank_accounts, subledger_documents, and subledger_settlements.
/// </summary>
public sealed class PostgresFinanceRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IFinanceRepository
{
    public async Task<string> NextJournalNumberAsync(Guid tenantId, Guid legalEntityId, int fiscalYear, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        var seq = await strategy.ExecuteAsync(async () =>
        {
            await db.Database.OpenConnectionAsync(ct);
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = """
                INSERT INTO finance.document_sequences (tenant_id, legal_entity_id, doc_type, fiscal_year, last_number)
                VALUES (@tid, @le, 'JV', @fy, 1)
                ON CONFLICT (tenant_id, legal_entity_id, doc_type, fiscal_year)
                DO UPDATE SET last_number = finance.document_sequences.last_number + 1
                RETURNING last_number;
                """;
            AddParam(cmd, "@tid", tenantId);
            AddParam(cmd, "@le", legalEntityId);
            AddParam(cmd, "@fy", fiscalYear);
            var result = await cmd.ExecuteScalarAsync(ct);
            return Convert.ToInt64(result);
        });
        return $"JV-{fiscalYear}-{seq:D6}";
    }

    public async Task<AccountRecord?> GetAccountByCodeAsync(Guid tenantId, Guid legalEntityId, string code, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.Code.ToUpper() == norm, ct);
    }

    public async Task<AccountRecord?> GetAccountByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<AccountRecord>> ListAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceAccounts.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task SaveAccountAsync(AccountRecord account, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceAccounts.AsNoTracking()
            .AnyAsync(x => x.TenantId == account.TenantId && x.Id == account.Id, ct);
        if (!exists) db.FinanceAccounts.Add(account);
        else db.FinanceAccounts.Update(account);
        await db.SaveChangesAsync(ct);
    }

    public async Task SaveCostCenterAsync(CostCenterRecord costCenter, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceCostCenters.AsNoTracking()
            .AnyAsync(x => x.TenantId == costCenter.TenantId && x.Id == costCenter.Id, ct);
        if (!exists) db.FinanceCostCenters.Add(costCenter);
        else db.FinanceCostCenters.Update(costCenter);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CostCenterRecord>> ListCostCentersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceCostCenters.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId)
            .OrderBy(x => x.Code)
            .ToListAsync(ct);
    }

    public async Task<FiscalPeriodRecord?> GetPeriodByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<FiscalPeriodRecord?> FindPeriodForDateAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset postingDateUtc, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(p => p.TenantId == tenantId
                                      && p.LegalEntityId == legalEntityId
                                      && postingDateUtc >= p.StartDateUtc
                                      && postingDateUtc <= p.EndDateUtc, ct);
    }

    public async Task<IReadOnlyList<FiscalPeriodRecord>> ListPeriodsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFiscalPeriods.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId)
            .OrderBy(x => x.StartDateUtc)
            .ToListAsync(ct);
    }

    public async Task SavePeriodAsync(FiscalPeriodRecord period, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.FinanceFiscalPeriods.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == period.TenantId && x.Id == period.Id, ct);
        if (existing is null)
        {
            db.FinanceFiscalPeriods.Add(period);
        }
        else
        {
            db.FinanceFiscalPeriods.Update(period);
            db.Entry(period).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<JournalEntryRecord?> GetJournalByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.FinanceJournalEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
        if (row is null) return null;
        var lines = await db.FinanceJournalLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.JournalEntryId == row.Id)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        return ToJournal(row, lines);
    }

    public async Task<JournalEntryRecord?> GetJournalByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.FinanceJournalEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
        if (row is null) return null;
        var lines = await db.FinanceJournalLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.JournalEntryId == row.Id)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        return ToJournal(row, lines);
    }

    public async Task<JournalEntryRecord?> GetReversalForJournalAsync(Guid tenantId, Guid legalEntityId, Guid originalJournalId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        var row = await db.FinanceJournalEntries.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.ReversesJournalId == originalJournalId, ct);
        if (row is null) return null;
        var lines = await db.FinanceJournalLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && l.JournalEntryId == row.Id)
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        return ToJournal(row, lines);
    }

    public async Task AppendJournalAsync(JournalEntryRecord entry, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var exists = await db.FinanceJournalEntries.AsNoTracking()
                .AnyAsync(x => x.TenantId == entry.TenantId && x.Id == entry.Id, ct);
            if (exists)
            {
                throw new InvalidOperationException("Posted GL journals are append-only.");
            }

            db.FinanceJournalEntries.Add(new JournalEntryRow
            {
                Id = entry.Id,
                TenantId = entry.TenantId,
                LegalEntityId = entry.LegalEntityId,
                FiscalPeriodId = entry.FiscalPeriodId,
                JournalNumber = entry.JournalNumber,
                PostingDateUtc = entry.PostingDateUtc,
                CurrencyCode = entry.CurrencyCode,
                Description = entry.Description,
                SourceDocType = entry.SourceDocType,
                SourceDocId = entry.SourceDocId,
                ReversesJournalId = entry.ReversesJournalId,
                IdempotencyKey = entry.IdempotencyKey.Trim(),
                CorrelationId = entry.CorrelationId,
                PostedBy = entry.PostedBy,
                PostedAtUtc = entry.PostedAtUtc
            });

            for (var i = 0; i < entry.Lines.Count; i++)
            {
                var l = entry.Lines[i];
                db.FinanceJournalLines.Add(new JournalLineRow
                {
                    Id = l.Id == Guid.Empty ? Guid.NewGuid() : l.Id,
                    TenantId = entry.TenantId,
                    JournalEntryId = entry.Id,
                    AccountId = l.AccountId,
                    BranchId = l.BranchId,
                    CostCenterId = l.CostCenterId,
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    Memo = l.Memo,
                    LineOrder = i
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var rows = await db.FinanceJournalEntries.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId)
            .OrderBy(x => x.PostingDateUtc)
            .ToListAsync(ct);
        if (rows.Count == 0) return [];

        var ids = rows.Select(r => r.Id).ToList();
        var allLines = await db.FinanceJournalLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && ids.Contains(l.JournalEntryId))
            .OrderBy(l => l.LineOrder)
            .ToListAsync(ct);
        var byJournal = allLines.GroupBy(l => l.JournalEntryId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<JournalLineRow>)g.ToList());

        return rows.Select(r => ToJournal(r, byJournal.TryGetValue(r.Id, out var ls) ? ls : [])).ToList();
    }

    public async Task<CashBankAccountRecord?> GetCashBankByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceCashBankAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task SaveCashBankAsync(CashBankAccountRecord account, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.FinanceCashBankAccounts.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == account.TenantId && x.Id == account.Id, ct);
        if (existing is null)
        {
            db.FinanceCashBankAccounts.Add(account);
        }
        else
        {
            db.FinanceCashBankAccounts.Update(account);
            db.Entry(account).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<SubledgerDocumentRecord?> GetSubledgerDocByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceSubledgerDocuments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<SubledgerDocumentRecord?> GetSubledgerDocByJournalIdAsync(Guid tenantId, Guid journalEntryId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceSubledgerDocuments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.JournalEntryId == journalEntryId, ct);
    }

    public async Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsAsync(Guid tenantId, Guid legalEntityId, SubledgerKind kind, Guid? controlAccountId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.FinanceSubledgerDocuments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.Kind == kind);
        if (controlAccountId.HasValue) q = q.Where(x => x.ControlAccountId == controlAccountId.Value);
        return await q.OrderBy(x => x.PostedAtUtc).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsByPartyAsync(Guid tenantId, SubledgerKind kind, Guid partyId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceSubledgerDocuments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Kind == kind && x.PartyId == partyId)
            .OrderBy(x => x.PostedAtUtc)
            .ToListAsync(ct);
    }

    public async Task SaveSubledgerDocAsync(SubledgerDocumentRecord doc, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var existing = await db.FinanceSubledgerDocuments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == doc.TenantId && x.Id == doc.Id, ct);
        if (existing is null)
        {
            db.FinanceSubledgerDocuments.Add(doc);
        }
        else
        {
            db.FinanceSubledgerDocuments.Update(doc);
            db.Entry(doc).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<SubledgerSettlementRecord?> GetSettlementByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(idempotencyKey)) return null;
        var key = idempotencyKey.Trim();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceSubledgerSettlements.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == key, ct);
    }

    public async Task SaveSettlementAsync(SubledgerSettlementRecord settlement, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceSubledgerSettlements.AsNoTracking()
            .AnyAsync(x => x.TenantId == settlement.TenantId && x.Id == settlement.Id, ct);
        if (!exists) db.FinanceSubledgerSettlements.Add(settlement);
        else db.FinanceSubledgerSettlements.Update(settlement);
        await db.SaveChangesAsync(ct);
    }

    private static JournalEntryRecord ToJournal(JournalEntryRow r, IReadOnlyList<JournalLineRow> lines) =>
        new(
            r.Id, r.TenantId, r.LegalEntityId, r.FiscalPeriodId, r.JournalNumber, r.PostingDateUtc,
            r.CurrencyCode, r.Description, r.SourceDocType, r.SourceDocId, r.ReversesJournalId,
            r.IdempotencyKey, r.CorrelationId,
            lines.Select(l => new JournalLineRecord(l.Id, l.AccountId, l.BranchId, l.CostCenterId, l.DebitAmount, l.CreditAmount, l.Memo)).ToList(),
            r.PostedBy, r.PostedAtUtc);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
