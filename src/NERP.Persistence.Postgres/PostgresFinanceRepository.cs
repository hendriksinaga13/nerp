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
public sealed class PostgresFinanceRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IFinanceRepository, IFinanceEnterpriseRepository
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

    // =========================================================================
    // Wave FIN-1..FIN-3: Direct Relational EF Core 8 (12 New finance.* Tables)
    // =========================================================================
    public async Task SaveExchangeRateAsync(ExchangeRateRecord rate, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceExchangeRates.AsNoTracking().AnyAsync(x => x.TenantId == rate.TenantId && x.Id == rate.Id, ct);
        if (!exists) db.FinanceExchangeRates.Add(rate);
        else db.FinanceExchangeRates.Update(rate);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ExchangeRateRecord>> ListExchangeRatesAsync(Guid tenantId, string? fromCurrency = null, string? toCurrency = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.FinanceExchangeRates.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (!string.IsNullOrWhiteSpace(fromCurrency)) { var f = fromCurrency.Trim().ToUpperInvariant(); q = q.Where(x => x.FromCurrency == f); }
        if (!string.IsNullOrWhiteSpace(toCurrency)) { var t = toCurrency.Trim().ToUpperInvariant(); q = q.Where(x => x.ToCurrency == t); }
        return await q.OrderByDescending(x => x.EffectiveDate).ToListAsync(ct);
    }

    public async Task<FxRevaluationRunRecord?> FindFxRevaluationAsync(Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, string targetCurrency, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        var curr = targetCurrency.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFxRevaluationRuns.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.FiscalPeriodId == fiscalPeriodId && x.TargetCurrency == curr, ct);
    }

    public async Task SaveFxRevaluationAsync(FxRevaluationRunRecord run, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceFxRevaluationRuns.AsNoTracking().AnyAsync(x => x.TenantId == run.TenantId && x.Id == run.Id, ct);
        if (!exists) db.FinanceFxRevaluationRuns.Add(run);
        else db.FinanceFxRevaluationRuns.Update(run);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<FxRevaluationRunRecord>> ListFxRevaluationsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFxRevaluationRuns.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.ExecutedAtUtc).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CashBankAccountRecord>> ListCashBankAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceCashBankAccounts.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveBankStatementAsync(BankStatementRecord statement, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceBankStatements.AsNoTracking().AnyAsync(x => x.TenantId == statement.TenantId && x.Id == statement.Id, ct);
        if (!exists) db.FinanceBankStatements.Add(statement);
        else db.FinanceBankStatements.Update(statement);
        await db.SaveChangesAsync(ct);
    }

    public async Task<BankStatementRecord?> GetBankStatementByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBankStatements.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<BankStatementRecord>> ListBankStatementsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBankStatements.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.PeriodEnd).ToListAsync(ct);
    }

    public async Task SaveBankStatementLineAsync(BankStatementLineRecord line, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceBankStatementLines.AsNoTracking().AnyAsync(x => x.TenantId == line.TenantId && x.Id == line.Id, ct);
        if (!exists) db.FinanceBankStatementLines.Add(line);
        else db.FinanceBankStatementLines.Update(line);
        await db.SaveChangesAsync(ct);
    }

    public async Task<BankStatementLineRecord?> GetBankStatementLineByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBankStatementLines.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<BankStatementLineRecord>> ListBankStatementLinesAsync(Guid tenantId, Guid bankStatementId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBankStatementLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.BankStatementId == bankStatementId).OrderBy(x => x.ValueDate).ToListAsync(ct);
    }

    public async Task<bool> IsJournalLineMatchedAsync(Guid tenantId, Guid journalLineId, Guid? excludeLineId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return false;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBankStatementLines.AsNoTracking()
            .AnyAsync(x => x.TenantId == tenantId && x.MatchedJournalLineId == journalLineId && (!excludeLineId.HasValue || x.Id != excludeLineId.Value), ct);
    }

    public async Task SaveCashTransferAsync(CashTransferRecord transfer, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceCashTransfers.AsNoTracking().AnyAsync(x => x.TenantId == transfer.TenantId && x.Id == transfer.Id, ct);
        if (!exists) db.FinanceCashTransfers.Add(transfer);
        else db.FinanceCashTransfers.Update(transfer);
        await db.SaveChangesAsync(ct);
    }

    public async Task<CashTransferRecord?> GetCashTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceCashTransfers.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey, ct);
    }

    public async Task<IReadOnlyList<CashTransferRecord>> ListCashTransfersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceCashTransfers.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task SavePettyCashVoucherAsync(PettyCashVoucherRecord voucher, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinancePettyCashVouchers.AsNoTracking().AnyAsync(x => x.TenantId == voucher.TenantId && x.Id == voucher.Id, ct);
        if (!exists) db.FinancePettyCashVouchers.Add(voucher);
        else db.FinancePettyCashVouchers.Update(voucher);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PettyCashVoucherRecord?> GetPettyCashVoucherByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinancePettyCashVouchers.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<PettyCashVoucherRecord>> ListPettyCashVouchersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinancePettyCashVouchers.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task SaveAssetCategoryAsync(AssetCategoryRecord category, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceAssetCategories.AsNoTracking().AnyAsync(x => x.TenantId == category.TenantId && x.Id == category.Id, ct);
        if (!exists) db.FinanceAssetCategories.Add(category);
        else db.FinanceAssetCategories.Update(category);
        await db.SaveChangesAsync(ct);
    }

    public async Task<AssetCategoryRecord?> GetAssetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceAssetCategories.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<AssetCategoryRecord>> ListAssetCategoriesAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceAssetCategories.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderBy(x => x.Code).ToListAsync(ct);
    }

    public async Task SaveFixedAssetAsync(FixedAssetRecord asset, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var currentVersion = await db.FinanceFixedAssets.AsNoTracking()
            .Where(x => x.TenantId == asset.TenantId && x.Id == asset.Id)
            .Select(x => (long?)x.Version)
            .FirstOrDefaultAsync(ct);
        if (currentVersion is null)
        {
            db.FinanceFixedAssets.Add(asset);
        }
        else
        {
            db.FinanceFixedAssets.Attach(asset);
            var entry = db.Entry(asset);
            entry.State = EntityState.Modified;
            entry.Property(x => x.Version).OriginalValue = currentVersion.Value;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<FixedAssetRecord?> GetFixedAssetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFixedAssets.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<FixedAssetRecord>> ListFixedAssetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceFixedAssets.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderBy(x => x.AssetCode).ToListAsync(ct);
    }

    public async Task SaveDepreciationScheduleAsync(AssetDepreciationScheduleRecord schedule, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceAssetDepreciationSchedules.AsNoTracking().AnyAsync(x => x.TenantId == schedule.TenantId && x.Id == schedule.Id, ct);
        if (!exists) db.FinanceAssetDepreciationSchedules.Add(schedule);
        else db.FinanceAssetDepreciationSchedules.Update(schedule);
        await db.SaveChangesAsync(ct);
    }

    public async Task<AssetDepreciationScheduleRecord?> FindDepreciationScheduleAsync(Guid tenantId, Guid fixedAssetId, Guid fiscalPeriodId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceAssetDepreciationSchedules.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.FixedAssetId == fixedAssetId && x.FiscalPeriodId == fiscalPeriodId, ct);
    }

    public async Task<IReadOnlyList<AssetDepreciationScheduleRecord>> ListDepreciationSchedulesAsync(Guid tenantId, Guid? fixedAssetId = null, Guid? fiscalPeriodId = null, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        var q = db.FinanceAssetDepreciationSchedules.AsNoTracking().Where(x => x.TenantId == tenantId);
        if (fixedAssetId.HasValue) q = q.Where(x => x.FixedAssetId == fixedAssetId.Value);
        if (fiscalPeriodId.HasValue) q = q.Where(x => x.FiscalPeriodId == fiscalPeriodId.Value);
        return await q.OrderByDescending(x => x.PostedAtUtc).ToListAsync(ct);
    }

    public async Task SaveBudgetAsync(BudgetRecord budget, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceBudgets.AsNoTracking().AnyAsync(x => x.TenantId == budget.TenantId && x.Id == budget.Id, ct);
        if (!exists) db.FinanceBudgets.Add(budget);
        else db.FinanceBudgets.Update(budget);
        await db.SaveChangesAsync(ct);
    }

    public async Task<BudgetRecord?> GetBudgetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBudgets.AsNoTracking().FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, ct);
    }

    public async Task<IReadOnlyList<BudgetRecord>> ListBudgetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBudgets.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.FiscalYear).ToListAsync(ct);
    }

    public async Task SaveBudgetLineAsync(BudgetLineRecord line, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinanceBudgetLines.AsNoTracking().AnyAsync(x => x.TenantId == line.TenantId && x.Id == line.Id, ct);
        if (!exists) db.FinanceBudgetLines.Add(line);
        else db.FinanceBudgetLines.Update(line);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<BudgetLineRecord>> ListBudgetLinesAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinanceBudgetLines.AsNoTracking().Where(x => x.TenantId == tenantId && x.BudgetId == budgetId).ToListAsync(ct);
    }

    public async Task SavePeriodClosingChecklistAsync(PeriodClosingChecklistRecord checklist, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var exists = await db.FinancePeriodClosingChecklists.AsNoTracking().AnyAsync(x => x.TenantId == checklist.TenantId && x.Id == checklist.Id, ct);
        if (!exists) db.FinancePeriodClosingChecklists.Add(checklist);
        else db.FinancePeriodClosingChecklists.Update(checklist);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PeriodClosingChecklistRecord?> FindPeriodClosingChecklistAsync(Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinancePeriodClosingChecklists.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.FiscalPeriodId == fiscalPeriodId, ct);
    }

    public async Task<IReadOnlyList<PeriodClosingChecklistRecord>> ListPeriodClosingChecklistsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.FinancePeriodClosingChecklists.AsNoTracking().Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.ClosedAtUtc).ToListAsync(ct);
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
