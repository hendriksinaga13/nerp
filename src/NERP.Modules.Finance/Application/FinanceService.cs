using NERP.Domain.Shared;
using NERP.Modules.Finance.Domain;

namespace NERP.Modules.Finance.Application;

public interface IFinanceRepository
{
    Task<string> NextJournalNumberAsync(Guid tenantId, Guid legalEntityId, int fiscalYear, CancellationToken ct = default);

    Task<AccountRecord?> GetAccountByCodeAsync(Guid tenantId, Guid legalEntityId, string code, CancellationToken ct = default);
    Task<AccountRecord?> GetAccountByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<AccountRecord>> ListAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SaveAccountAsync(AccountRecord account, CancellationToken ct = default);

    Task SaveCostCenterAsync(CostCenterRecord costCenter, CancellationToken ct = default);
    Task<IReadOnlyList<CostCenterRecord>> ListCostCentersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    Task<FiscalPeriodRecord?> GetPeriodByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<FiscalPeriodRecord?> FindPeriodForDateAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset postingDateUtc, CancellationToken ct = default);
    Task SavePeriodAsync(FiscalPeriodRecord period, CancellationToken ct = default);

    Task<JournalEntryRecord?> GetJournalByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<JournalEntryRecord?> GetJournalByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task AppendJournalAsync(JournalEntryRecord entry, CancellationToken ct = default);
    Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    Task<CashBankAccountRecord?> GetCashBankByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveCashBankAsync(CashBankAccountRecord account, CancellationToken ct = default);

    Task<SubledgerDocumentRecord?> GetSubledgerDocByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsAsync(Guid tenantId, Guid legalEntityId, SubledgerKind kind, Guid? controlAccountId = null, CancellationToken ct = default);
    Task SaveSubledgerDocAsync(SubledgerDocumentRecord doc, CancellationToken ct = default);

    Task<SubledgerSettlementRecord?> GetSettlementByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveSettlementAsync(SubledgerSettlementRecord settlement, CancellationToken ct = default);
}

public sealed record JournalLineInput(Guid AccountId, decimal DebitAmount, decimal CreditAmount, Guid? BranchId = null, Guid? CostCenterId = null, string? Memo = null);

public sealed class FinanceService(IFinanceRepository repository, IClock clock)
{
    public async Task<Result<AccountRecord>> CreateAccountAsync(
        Guid tenantId,
        Guid legalEntityId,
        string code,
        string name,
        AccountType accountType,
        Guid? parentAccountId,
        bool isPostable = true,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<AccountRecord>.Failure("FIN_INVALID_ACCOUNT", "Account code and name are required.");
        }

        var normalized = code.Trim().ToUpperInvariant();
        if (await repository.GetAccountByCodeAsync(tenantId, legalEntityId, normalized, ct) is not null)
        {
            return Result<AccountRecord>.Failure("FIN_DUPLICATE_ACCOUNT", $"Account code '{normalized}' already exists.");
        }

        var account = new AccountRecord(Guid.NewGuid(), tenantId, legalEntityId, normalized, name.Trim(), accountType, parentAccountId, isPostable, true, clock.UtcNow);
        await repository.SaveAccountAsync(account, ct);
        return Result<AccountRecord>.Success(account);
    }

    public async Task<Result<CostCenterRecord>> CreateCostCenterAsync(Guid tenantId, Guid legalEntityId, string code, string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<CostCenterRecord>.Failure("FIN_INVALID_COST_CENTER", "Cost center code and name are required.");
        }

        var cc = new CostCenterRecord(Guid.NewGuid(), tenantId, legalEntityId, code.Trim().ToUpperInvariant(), name.Trim(), true);
        await repository.SaveCostCenterAsync(cc, ct);
        return Result<CostCenterRecord>.Success(cc);
    }

    public async Task<Result<FiscalPeriodRecord>> CreateFiscalPeriodAsync(Guid tenantId, Guid legalEntityId, string code, DateTimeOffset startDateUtc, DateTimeOffset endDateUtc, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || endDateUtc <= startDateUtc)
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_INVALID_PERIOD", "Valid period code and start < end dates are required.");
        }

        var period = new FiscalPeriodRecord(Guid.NewGuid(), tenantId, legalEntityId, code.Trim().ToUpperInvariant(), startDateUtc, endDateUtc, FiscalPeriodStatus.Open, null, 0);
        await repository.SavePeriodAsync(period, ct);
        return Result<FiscalPeriodRecord>.Success(period);
    }

    public async Task<Result<FiscalPeriodRecord>> ClosePeriodAsync(Guid tenantId, Guid periodId, CancellationToken ct = default)
    {
        var period = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
        if (period is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
        if (period.Status == FiscalPeriodStatus.Locked) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_LOCKED", "Fiscal period is permanently locked.");

        var updated = period with { Status = FiscalPeriodStatus.Closed, Version = period.Version + 1 };
        await repository.SavePeriodAsync(updated, ct);
        return Result<FiscalPeriodRecord>.Success(updated);
    }

    public async Task<Result<FiscalPeriodRecord>> ReopenPeriodAsync(Guid tenantId, Guid periodId, string reason, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_REASON_REQUIRED", "Reopen reason is mandatory for audit.");
        }

        var period = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
        if (period is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
        if (period.Status == FiscalPeriodStatus.Locked) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_LOCKED", "Locked fiscal period cannot be reopened.");

        var updated = period with { Status = FiscalPeriodStatus.Open, ReopenReason = reason.Trim(), Version = period.Version + 1 };
        await repository.SavePeriodAsync(updated, ct);
        return Result<FiscalPeriodRecord>.Success(updated);
    }

    public async Task<Result<JournalEntryRecord>> PostJournalAsync(
        Guid tenantId,
        Guid legalEntityId,
        DateTimeOffset postingDateUtc,
        string currencyCode,
        string description,
        string sourceDocType,
        string sourceDocId,
        IReadOnlyList<JournalLineInput> lineInputs,
        string idempotencyKey,
        string correlationId,
        string actor,
        Guid? reversesJournalId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<JournalEntryRecord>.Failure("FIN_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for journal posting.");
        }

        var existing = await repository.GetJournalByIdempotencyAsync(tenantId, idempotencyKey.Trim(), ct);
        if (existing is not null)
        {
            return Result<JournalEntryRecord>.Success(existing);
        }

        if (lineInputs.Count < 2)
        {
            return Result<JournalEntryRecord>.Failure("FIN_JOURNAL_MIN_LINES", "Double-entry journal requires at least 2 lines.");
        }

        var period = await repository.FindPeriodForDateAsync(tenantId, legalEntityId, postingDateUtc, ct);
        if (period is null || period.Status != FiscalPeriodStatus.Open)
        {
            return Result<JournalEntryRecord>.Failure("FIN_PERIOD_CLOSED",
                $"Posting date {postingDateUtc:yyyy-MM-dd} does not fall in an OPEN fiscal period.");
        }

        var lines = new List<JournalLineRecord>();
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;

        foreach (var input in lineInputs)
        {
            if (input.DebitAmount < 0m || input.CreditAmount < 0m
                || (input.DebitAmount == 0m && input.CreditAmount == 0m)
                || (input.DebitAmount > 0m && input.CreditAmount > 0m))
            {
                return Result<JournalEntryRecord>.Failure("FIN_INVALID_LINE", "Each journal line must have strictly one positive side (debit XOR credit).");
            }

            var acc = await repository.GetAccountByIdAsync(tenantId, input.AccountId, ct);
            if (acc is null || acc.LegalEntityId != legalEntityId || !acc.IsPostable)
            {
                return Result<JournalEntryRecord>.Failure("FIN_ACCOUNT_NOT_POSTABLE", $"Account {input.AccountId} is missing or not postable for legal entity.");
            }

            totalDebit += input.DebitAmount;
            totalCredit += input.CreditAmount;
            lines.Add(new JournalLineRecord(Guid.NewGuid(), acc.Id, input.BranchId, input.CostCenterId, input.DebitAmount, input.CreditAmount, input.Memo?.Trim()));
        }

        if (totalDebit <= 0m || totalDebit != totalCredit)
        {
            return Result<JournalEntryRecord>.Failure("FIN_JOURNAL_UNBALANCED",
                $"Journal entry is unbalanced: totalDebit={totalDebit}, totalCredit={totalCredit}.");
        }

        var jvNo = await repository.NextJournalNumberAsync(tenantId, legalEntityId, postingDateUtc.Year, ct);
        var entry = new JournalEntryRecord(
            Guid.NewGuid(), tenantId, legalEntityId, period.Id, jvNo, postingDateUtc,
            string.IsNullOrWhiteSpace(currencyCode) ? "IDR" : currencyCode.Trim().ToUpperInvariant(),
            description.Trim(), sourceDocType, sourceDocId, reversesJournalId,
            idempotencyKey.Trim(), correlationId, lines, actor, clock.UtcNow);

        await repository.AppendJournalAsync(entry, ct);
        return Result<JournalEntryRecord>.Success(entry);
    }

    public async Task<Result<JournalEntryRecord>> ReverseJournalAsync(
        Guid tenantId,
        Guid journalId,
        DateTimeOffset reversalDateUtc,
        string reason,
        string idempotencyKey,
        string correlationId,
        string actor,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<JournalEntryRecord>.Failure("FIN_REASON_REQUIRED", "Reversal reason is mandatory.");
        }

        var original = await repository.GetJournalByIdAsync(tenantId, journalId, ct);
        if (original is null) return Result<JournalEntryRecord>.Failure("FIN_JOURNAL_NOT_FOUND", "Journal entry not found.");

        var flipped = original.Lines.Select(l => new JournalLineInput(l.AccountId, l.CreditAmount, l.DebitAmount, l.BranchId, l.CostCenterId, $"Reversal: {reason.Trim()}")).ToList();
        return await PostJournalAsync(
            tenantId, original.LegalEntityId, reversalDateUtc, original.CurrencyCode,
            $"Reversal of {original.JournalNumber}: {reason.Trim()}", "JOURNAL_REVERSAL", original.JournalNumber,
            flipped, idempotencyKey, correlationId, actor, original.Id, ct);
    }

    public async Task<Result<CashBankAccountRecord>> CreateCashBankAccountAsync(
        Guid tenantId, Guid legalEntityId, Guid glAccountId, string code, string name, string currencyCode, CancellationToken ct = default)
    {
        var gl = await repository.GetAccountByIdAsync(tenantId, glAccountId, ct);
        if (gl is null || gl.LegalEntityId != legalEntityId || gl.AccountType != AccountType.Asset)
        {
            return Result<CashBankAccountRecord>.Failure("FIN_INVALID_CASH_GL", "Cash/Bank account must link to a valid Asset GL account.");
        }

        var cb = new CashBankAccountRecord(Guid.NewGuid(), tenantId, legalEntityId, glAccountId, code.Trim().ToUpperInvariant(), name.Trim(), string.IsNullOrWhiteSpace(currencyCode) ? "IDR" : currencyCode.Trim().ToUpperInvariant(), 0m, 0);
        await repository.SaveCashBankAsync(cb, ct);
        return Result<CashBankAccountRecord>.Success(cb);
    }

    public async Task<Result<SubledgerDocumentRecord>> RecordArInvoiceAsync(
        Guid tenantId, Guid legalEntityId, Guid customerId, Guid arControlAccountId, Guid revenueAccountId,
        string sourceDocNo, decimal totalAmount, string currencyCode, DateTimeOffset postingDateUtc,
        string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        if (totalAmount <= 0m) return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_AMOUNT", "Amount must be > 0.");

        var jvRes = await PostJournalAsync(
            tenantId, legalEntityId, postingDateUtc, currencyCode,
            $"AR Invoice {sourceDocNo}", "AR_INVOICE", sourceDocNo,
            [
                new JournalLineInput(arControlAccountId, totalAmount, 0m, Memo: $"AR {sourceDocNo}"),
                new JournalLineInput(revenueAccountId, 0m, totalAmount, Memo: $"Revenue {sourceDocNo}")
            ],
            idempotencyKey, correlationId, actor, null, ct);

        if (!jvRes.IsSuccess || jvRes.Value is null) return Result<SubledgerDocumentRecord>.Failure(jvRes.Error!.Code, jvRes.Error.Message);

        var doc = new SubledgerDocumentRecord(Guid.NewGuid(), tenantId, legalEntityId, SubledgerKind.ArInvoice, customerId, arControlAccountId, sourceDocNo, currencyCode, totalAmount, 0m, jvRes.Value.Id, postingDateUtc, 0);
        await repository.SaveSubledgerDocAsync(doc, ct);
        return Result<SubledgerDocumentRecord>.Success(doc);
    }

    public async Task<Result<SubledgerDocumentRecord>> RecordApBillAsync(
        Guid tenantId, Guid legalEntityId, Guid supplierId, Guid apControlAccountId, Guid expenseOrClearingAccountId,
        string sourceDocNo, decimal totalAmount, string currencyCode, DateTimeOffset postingDateUtc,
        string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        if (totalAmount <= 0m) return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_AMOUNT", "Amount must be > 0.");

        var jvRes = await PostJournalAsync(
            tenantId, legalEntityId, postingDateUtc, currencyCode,
            $"AP Bill {sourceDocNo}", "AP_BILL", sourceDocNo,
            [
                new JournalLineInput(expenseOrClearingAccountId, totalAmount, 0m, Memo: $"Expense/Clearing {sourceDocNo}"),
                new JournalLineInput(apControlAccountId, 0m, totalAmount, Memo: $"AP {sourceDocNo}")
            ],
            idempotencyKey, correlationId, actor, null, ct);

        if (!jvRes.IsSuccess || jvRes.Value is null) return Result<SubledgerDocumentRecord>.Failure(jvRes.Error!.Code, jvRes.Error.Message);

        var doc = new SubledgerDocumentRecord(Guid.NewGuid(), tenantId, legalEntityId, SubledgerKind.ApBill, supplierId, apControlAccountId, sourceDocNo, currencyCode, totalAmount, 0m, jvRes.Value.Id, postingDateUtc, 0);
        await repository.SaveSubledgerDocAsync(doc, ct);
        return Result<SubledgerDocumentRecord>.Success(doc);
    }

    public Task<SubledgerDocumentRecord?> GetSubledgerDocumentAsync(Guid tenantId, Guid subledgerDocumentId, CancellationToken ct = default) =>
        tenantId == Guid.Empty
            ? Task.FromResult<SubledgerDocumentRecord?>(null)
            : repository.GetSubledgerDocByIdAsync(tenantId, subledgerDocumentId, ct);

    public async Task<Result<SubledgerSettlementRecord>> PostSettlementAsync(
        Guid tenantId, Guid subledgerDocId, Guid cashBankAccountId, decimal amount, DateTimeOffset postingDateUtc,
        string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || amount <= 0m)
        {
            return Result<SubledgerSettlementRecord>.Failure("FIN_INVALID_SETTLEMENT", "Idempotency-Key and positive amount are required.");
        }

        var existing = await repository.GetSettlementByIdempotencyAsync(tenantId, idempotencyKey.Trim(), ct);
        if (existing is not null) return Result<SubledgerSettlementRecord>.Success(existing);

        var doc = await repository.GetSubledgerDocByIdAsync(tenantId, subledgerDocId, ct);
        if (doc is null) return Result<SubledgerSettlementRecord>.Failure("FIN_SUBLEDGER_NOT_FOUND", "Subledger document not found.");

        if (amount > doc.OpenAmount)
        {
            return Result<SubledgerSettlementRecord>.Failure("FIN_OVER_ALLOCATION",
                $"Settlement amount {amount} exceeds open balance {doc.OpenAmount}.");
        }

        var cb = await repository.GetCashBankByIdAsync(tenantId, cashBankAccountId, ct);
        if (cb is null || cb.LegalEntityId != doc.LegalEntityId)
        {
            return Result<SubledgerSettlementRecord>.Failure("FIN_CASH_ACCOUNT_NOT_FOUND", "Cash/Bank account not found.");
        }

        // AR Receipt: Dr Cash/Bank, Cr AR Control. AP Payment: Dr AP Control, Cr Cash/Bank.
        JournalLineInput[] lines = doc.Kind == SubledgerKind.ArInvoice
            ? [new JournalLineInput(cb.GlAccountId, amount, 0m, Memo: $"AR Receipt {doc.SourceDocNo}"), new JournalLineInput(doc.ControlAccountId, 0m, amount, Memo: $"Clear AR {doc.SourceDocNo}")]
            : [new JournalLineInput(doc.ControlAccountId, amount, 0m, Memo: $"Clear AP {doc.SourceDocNo}"), new JournalLineInput(cb.GlAccountId, 0m, amount, Memo: $"AP Payment {doc.SourceDocNo}")];

        var jvRes = await PostJournalAsync(
            tenantId, doc.LegalEntityId, postingDateUtc, doc.CurrencyCode,
            $"{(doc.Kind == SubledgerKind.ArInvoice ? "AR Receipt" : "AP Payment")} for {doc.SourceDocNo}",
            doc.Kind == SubledgerKind.ArInvoice ? "AR_RECEIPT" : "AP_PAYMENT",
            doc.SourceDocNo, lines, $"jv:{idempotencyKey.Trim()}", correlationId, actor, null, ct);

        if (!jvRes.IsSuccess || jvRes.Value is null) return Result<SubledgerSettlementRecord>.Failure(jvRes.Error!.Code, jvRes.Error.Message);

        await repository.SaveSubledgerDocAsync(doc with { SettledAmount = doc.SettledAmount + amount, Version = doc.Version + 1 }, ct);
        var cashDelta = doc.Kind == SubledgerKind.ArInvoice ? amount : -amount;
        await repository.SaveCashBankAsync(cb with { CurrentBalance = cb.CurrentBalance + cashDelta, Version = cb.Version + 1 }, ct);

        var settlement = new SubledgerSettlementRecord(Guid.NewGuid(), tenantId, doc.LegalEntityId, doc.Id, cb.Id, amount, jvRes.Value.Id, idempotencyKey.Trim(), actor, clock.UtcNow);
        await repository.SaveSettlementAsync(settlement, ct);
        return Result<SubledgerSettlementRecord>.Success(settlement);
    }

    public async Task<SubledgerReconciliationReport> ReconcileSubledgerAsync(Guid tenantId, Guid legalEntityId, SubledgerKind kind, Guid controlAccountId, CancellationToken ct = default)
    {
        var docs = await repository.ListSubledgerDocsAsync(tenantId, legalEntityId, kind, controlAccountId, ct);
        var subledgerOpen = docs.Sum(d => d.OpenAmount);

        var journals = await repository.ListJournalsAsync(tenantId, legalEntityId, ct);
        var glLines = journals.SelectMany(j => j.Lines).Where(l => l.AccountId == controlAccountId).ToList();
        var glBalance = kind == SubledgerKind.ArInvoice
            ? glLines.Sum(l => l.DebitAmount - l.CreditAmount)   // Asset (normal debit)
            : glLines.Sum(l => l.CreditAmount - l.DebitAmount);  // Liability (normal credit)

        return new SubledgerReconciliationReport(tenantId, legalEntityId, kind, controlAccountId, subledgerOpen, glBalance, subledgerOpen == glBalance, clock.UtcNow);
    }

    public async Task<TrialBalanceReport> GetTrialBalanceAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset asOfUtc, CancellationToken ct = default)
    {
        var accounts = (await repository.ListAccountsAsync(tenantId, legalEntityId, ct)).ToDictionary(a => a.Id);
        var journals = (await repository.ListJournalsAsync(tenantId, legalEntityId, ct)).Where(j => j.PostingDateUtc <= asOfUtc).ToList();

        var grouped = journals
            .SelectMany(j => j.Lines)
            .GroupBy(l => l.AccountId)
            .Select(g =>
            {
                var acc = accounts[g.Key];
                var dr = g.Sum(x => x.DebitAmount);
                var cr = g.Sum(x => x.CreditAmount);
                var net = acc.AccountType is AccountType.Asset or AccountType.Expense ? dr - cr : cr - dr;
                return new TrialBalanceLine(acc.Id, acc.Code, acc.Name, acc.AccountType, dr, cr, net);
            })
            .OrderBy(l => l.AccountCode)
            .ToList();

        var totalDr = grouped.Sum(l => l.TotalDebit);
        var totalCr = grouped.Sum(l => l.TotalCredit);
        return new TrialBalanceReport(tenantId, legalEntityId, asOfUtc, grouped, totalDr, totalCr, totalDr == totalCr);
    }

    public async Task<ProfitAndLossReport> GetProfitAndLossAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
    {
        var accounts = (await repository.ListAccountsAsync(tenantId, legalEntityId, ct)).ToDictionary(a => a.Id);
        var lines = (await repository.ListJournalsAsync(tenantId, legalEntityId, ct))
            .Where(j => j.PostingDateUtc >= fromUtc && j.PostingDateUtc <= toUtc)
            .SelectMany(j => j.Lines)
            .ToList();

        var revenue = lines.Where(l => accounts[l.AccountId].AccountType == AccountType.Revenue).Sum(l => l.CreditAmount - l.DebitAmount);
        var expense = lines.Where(l => accounts[l.AccountId].AccountType == AccountType.Expense).Sum(l => l.DebitAmount - l.CreditAmount);
        return new ProfitAndLossReport(tenantId, legalEntityId, fromUtc, toUtc, revenue, expense, revenue - expense);
    }

    public async Task<BalanceSheetReport> GetBalanceSheetAsync(Guid tenantId, Guid legalEntityId, DateTimeOffset asOfUtc, CancellationToken ct = default)
    {
        var tb = await GetTrialBalanceAsync(tenantId, legalEntityId, asOfUtc, ct);
        var assets = tb.Lines.Where(l => l.AccountType == AccountType.Asset).Sum(l => l.NetBalance);
        var liabilities = tb.Lines.Where(l => l.AccountType == AccountType.Liability).Sum(l => l.NetBalance);
        var baseEquity = tb.Lines.Where(l => l.AccountType == AccountType.Equity).Sum(l => l.NetBalance);
        var revenue = tb.Lines.Where(l => l.AccountType == AccountType.Revenue).Sum(l => l.NetBalance);
        var expense = tb.Lines.Where(l => l.AccountType == AccountType.Expense).Sum(l => l.NetBalance);
        var currentNetIncome = revenue - expense;
        var totalEquity = baseEquity + currentNetIncome;

        return new BalanceSheetReport(tenantId, legalEntityId, asOfUtc, assets, liabilities, totalEquity, currentNetIncome, assets == liabilities + totalEquity);
    }

    public Task<IReadOnlyList<AccountRecord>> ListAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) => repository.ListAccountsAsync(tenantId, legalEntityId, ct);
    public Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) => repository.ListJournalsAsync(tenantId, legalEntityId, ct);
}
