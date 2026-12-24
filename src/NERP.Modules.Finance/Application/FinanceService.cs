using System.Collections.Concurrent;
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
    Task<IReadOnlyList<FiscalPeriodRecord>> ListPeriodsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SavePeriodAsync(FiscalPeriodRecord period, CancellationToken ct = default);

    Task<JournalEntryRecord?> GetJournalByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<JournalEntryRecord?> GetJournalByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task<JournalEntryRecord?> GetReversalForJournalAsync(Guid tenantId, Guid legalEntityId, Guid originalJournalId, CancellationToken ct = default);
    Task AppendJournalAsync(JournalEntryRecord entry, CancellationToken ct = default);
    Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    Task<CashBankAccountRecord?> GetCashBankByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task SaveCashBankAsync(CashBankAccountRecord account, CancellationToken ct = default);

    Task<SubledgerDocumentRecord?> GetSubledgerDocByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<SubledgerDocumentRecord?> GetSubledgerDocByJournalIdAsync(Guid tenantId, Guid journalEntryId, CancellationToken ct = default);
    Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsAsync(Guid tenantId, Guid legalEntityId, SubledgerKind kind, Guid? controlAccountId = null, CancellationToken ct = default);
    Task<IReadOnlyList<SubledgerDocumentRecord>> ListSubledgerDocsByPartyAsync(Guid tenantId, SubledgerKind kind, Guid partyId, CancellationToken ct = default);
    Task SaveSubledgerDocAsync(SubledgerDocumentRecord doc, CancellationToken ct = default);

    Task<SubledgerSettlementRecord?> GetSettlementByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task SaveSettlementAsync(SubledgerSettlementRecord settlement, CancellationToken ct = default);
}

public sealed record JournalLineInput(Guid AccountId, decimal DebitAmount, decimal CreditAmount, Guid? BranchId = null, Guid? CostCenterId = null, string? Memo = null);

public sealed class FinanceService(IFinanceRepository repository, IClock clock)
{
    private readonly SemaphoreSlim[] _leStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private readonly SemaphoreSlim[] _docStripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private SemaphoreSlim GetLegalEntityLock(Guid tenantId, Guid legalEntityId) =>
        _leStripes[(int)((uint)HashCode.Combine(tenantId, legalEntityId) % (uint)_leStripes.Length)];

    private SemaphoreSlim GetDocLock(Guid tenantId, Guid subledgerDocId) =>
        _docStripes[(int)((uint)HashCode.Combine(tenantId, subledgerDocId) % (uint)_docStripes.Length)];

    private static bool TryNormalizeCurrencyCode(string? currencyCode, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            normalized = "IDR";
            return true;
        }

        var trimmed = currencyCode.Trim().ToUpperInvariant();
        if (trimmed.Length != 3 || !trimmed.All(char.IsAsciiLetter))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = trimmed;
        return true;
    }

    public async Task<decimal> GetCustomerOpenArExposureAsync(
        Guid tenantId,
        Guid customerId,
        string currencyCode,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || customerId == Guid.Empty)
        {
            return 0m;
        }

        var targetCurrency = string.IsNullOrWhiteSpace(currencyCode) ? "IDR" : currencyCode.Trim().ToUpperInvariant();
        var docs = await repository.ListSubledgerDocsByPartyAsync(tenantId, SubledgerKind.ArInvoice, customerId, ct);
        return docs
            .Where(d => string.Equals(d.CurrencyCode, targetCurrency, StringComparison.OrdinalIgnoreCase) && d.OpenAmount > 0m)
            .Sum(d => d.OpenAmount);
    }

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
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
        {
            return Result<AccountRecord>.Failure("FIN_INVALID_ACCOUNT", "TenantId and LegalEntityId must be non-empty GUIDs.");
        }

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
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
        {
            return Result<CostCenterRecord>.Failure("FIN_INVALID_COST_CENTER", "TenantId and LegalEntityId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<CostCenterRecord>.Failure("FIN_INVALID_COST_CENTER", "Cost center code and name are required.");
        }

        var cc = new CostCenterRecord(Guid.NewGuid(), tenantId, legalEntityId, code.Trim().ToUpperInvariant(), name.Trim(), true);
        await repository.SaveCostCenterAsync(cc, ct);
        return Result<CostCenterRecord>.Success(cc);
    }

    public Task<IReadOnlyList<CostCenterRecord>> ListCostCentersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) =>
        repository.ListCostCentersAsync(tenantId, legalEntityId, ct);

    public async Task<Result<FiscalPeriodRecord>> CreateFiscalPeriodAsync(Guid tenantId, Guid legalEntityId, string code, DateTimeOffset startDateUtc, DateTimeOffset endDateUtc, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_INVALID_PERIOD", "TenantId and LegalEntityId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(code) || endDateUtc <= startDateUtc)
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_INVALID_PERIOD", "Valid period code and start < end dates are required.");
        }

        var normalizedCode = code.Trim().ToUpperInvariant();
        var leLock = GetLegalEntityLock(tenantId, legalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var existingPeriods = await repository.ListPeriodsAsync(tenantId, legalEntityId, ct);
            if (existingPeriods.Any(p => string.Equals(p.Code, normalizedCode, StringComparison.OrdinalIgnoreCase)))
            {
                return Result<FiscalPeriodRecord>.Failure("FIN_DUPLICATE_PERIOD", $"Fiscal period code '{normalizedCode}' already exists.");
            }

            if (existingPeriods.Any(p => p.StartDateUtc <= endDateUtc && startDateUtc <= p.EndDateUtc))
            {
                return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_OVERLAP", "Fiscal period date range overlaps with an existing fiscal period.");
            }

            var period = new FiscalPeriodRecord(Guid.NewGuid(), tenantId, legalEntityId, normalizedCode, startDateUtc, endDateUtc, FiscalPeriodStatus.Open, null, 0);
            await repository.SavePeriodAsync(period, ct);
            return Result<FiscalPeriodRecord>.Success(period);
        }
        finally
        {
            leLock.Release();
        }
    }

    public Task<FiscalPeriodRecord?> GetPeriodByIdAsync(Guid tenantId, Guid periodId, CancellationToken ct = default) =>
        tenantId == Guid.Empty || periodId == Guid.Empty
            ? Task.FromResult<FiscalPeriodRecord?>(null)
            : repository.GetPeriodByIdAsync(tenantId, periodId, ct);

    public async Task<Result<FiscalPeriodRecord>> ClosePeriodAsync(Guid tenantId, Guid periodId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || periodId == Guid.Empty)
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
        }

        var initial = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
        if (initial is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");

        var leLock = GetLegalEntityLock(tenantId, initial.LegalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var period = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
            if (period is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
            if (period.Status == FiscalPeriodStatus.Locked) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_LOCKED", "Fiscal period is permanently locked.");
            if (period.Status == FiscalPeriodStatus.Closed) return Result<FiscalPeriodRecord>.Success(period);

            var updated = period with { Status = FiscalPeriodStatus.Closed, Version = period.Version + 1 };
            await repository.SavePeriodAsync(updated, ct);
            return Result<FiscalPeriodRecord>.Success(updated);
        }
        finally
        {
            leLock.Release();
        }
    }

    public async Task<Result<FiscalPeriodRecord>> ReopenPeriodAsync(Guid tenantId, Guid periodId, string reason, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || periodId == Guid.Empty)
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_REASON_REQUIRED", "Reopen reason is mandatory for audit.");
        }

        var initial = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
        if (initial is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");

        var leLock = GetLegalEntityLock(tenantId, initial.LegalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var period = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
            if (period is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
            if (period.Status == FiscalPeriodStatus.Locked) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_LOCKED", "Locked fiscal period cannot be reopened.");
            if (period.Status == FiscalPeriodStatus.Open) return Result<FiscalPeriodRecord>.Success(period);

            var updated = period with { Status = FiscalPeriodStatus.Open, ReopenReason = reason.Trim(), Version = period.Version + 1 };
            await repository.SavePeriodAsync(updated, ct);
            return Result<FiscalPeriodRecord>.Success(updated);
        }
        finally
        {
            leLock.Release();
        }
    }

    public async Task<Result<FiscalPeriodRecord>> LockPeriodAsync(Guid tenantId, Guid periodId, string reason, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || periodId == Guid.Empty)
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<FiscalPeriodRecord>.Failure("FIN_REASON_REQUIRED", "Lock reason is mandatory for permanent period lock audit.");
        }

        var initial = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
        if (initial is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");

        var leLock = GetLegalEntityLock(tenantId, initial.LegalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var period = await repository.GetPeriodByIdAsync(tenantId, periodId, ct);
            if (period is null) return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_NOT_FOUND", "Fiscal period not found.");
            if (period.Status == FiscalPeriodStatus.Locked) return Result<FiscalPeriodRecord>.Success(period);
            if (period.Status == FiscalPeriodStatus.Open)
            {
                return Result<FiscalPeriodRecord>.Failure("FIN_PERIOD_MUST_BE_CLOSED", "Fiscal period must be closed before permanent locking.");
            }

            var updated = period with { Status = FiscalPeriodStatus.Locked, Version = period.Version + 1 };
            await repository.SavePeriodAsync(updated, ct);
            return Result<FiscalPeriodRecord>.Success(updated);
        }
        finally
        {
            leLock.Release();
        }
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
        var leLock = GetLegalEntityLock(tenantId, legalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            return await PostJournalCoreAsync(
                tenantId, legalEntityId, postingDateUtc, currencyCode, description,
                sourceDocType, sourceDocId, lineInputs, idempotencyKey, correlationId, actor, reversesJournalId, ct);
        }
        finally
        {
            leLock.Release();
        }
    }

    private async Task<Result<JournalEntryRecord>> PostJournalCoreAsync(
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
        Guid? reversesJournalId,
        CancellationToken ct)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty)
        {
            return Result<JournalEntryRecord>.Failure("FIN_INVALID_REFERENCE", "TenantId and LegalEntityId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<JournalEntryRecord>.Failure("FIN_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for journal posting.");
        }

        var trimmedIdem = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var existing = await repository.GetJournalByIdempotencyAsync(tenantId, trimmedIdem, ct);
        if (existing is not null)
        {
            return Result<JournalEntryRecord>.Success(existing);
        }

        if (lineInputs is null || lineInputs.Count < 2)
        {
            return Result<JournalEntryRecord>.Failure("FIN_JOURNAL_MIN_LINES", "Double-entry journal requires at least 2 lines.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<JournalEntryRecord>.Failure("FIN_INVALID_CURRENCY", "Currency code must be a valid 3-letter ISO-4217 code.");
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
            if (input is null
                || input.AccountId == Guid.Empty
                || input.DebitAmount < 0m
                || input.CreditAmount < 0m
                || (input.DebitAmount == 0m && input.CreditAmount == 0m)
                || (input.DebitAmount > 0m && input.CreditAmount > 0m))
            {
                return Result<JournalEntryRecord>.Failure("FIN_INVALID_LINE", "Each journal line must have a valid AccountId and strictly one positive side (debit XOR credit).");
            }

            var acc = await repository.GetAccountByIdAsync(tenantId, input.AccountId, ct);
            if (acc is null || acc.LegalEntityId != legalEntityId || !acc.IsPostable || !acc.IsActive)
            {
                return Result<JournalEntryRecord>.Failure("FIN_ACCOUNT_NOT_POSTABLE", $"Account {input.AccountId} is missing, inactive, or not postable for legal entity.");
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
            normalizedCurrency,
            (description ?? string.Empty).Trim(),
            (sourceDocType ?? string.Empty).Trim(),
            (sourceDocId ?? string.Empty).Trim(),
            reversesJournalId,
            trimmedIdem,
            (correlationId ?? string.Empty).Trim(),
            lines,
            actor,
            clock.UtcNow);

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
        if (tenantId == Guid.Empty || journalId == Guid.Empty)
        {
            return Result<JournalEntryRecord>.Failure("FIN_INVALID_REFERENCE", "TenantId and JournalId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return Result<JournalEntryRecord>.Failure("FIN_REASON_REQUIRED", "Reversal reason is mandatory.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Result<JournalEntryRecord>.Failure("FIN_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required for journal reversal.");
        }

        var original = await repository.GetJournalByIdAsync(tenantId, journalId, ct);
        if (original is null) return Result<JournalEntryRecord>.Failure("FIN_JOURNAL_NOT_FOUND", "Journal entry not found.");

        var leLock = GetLegalEntityLock(tenantId, original.LegalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var trimmedIdem = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
            var existingByIdem = await repository.GetJournalByIdempotencyAsync(tenantId, trimmedIdem, ct);
            if (existingByIdem is not null)
            {
                return Result<JournalEntryRecord>.Success(existingByIdem);
            }

            if (original.ReversesJournalId.HasValue)
            {
                return Result<JournalEntryRecord>.Failure("FIN_CANNOT_REVERSE_REVERSAL", "A reversal journal entry cannot itself be reversed.");
            }

            if (await repository.GetReversalForJournalAsync(tenantId, original.LegalEntityId, original.Id, ct) is not null)
            {
                return Result<JournalEntryRecord>.Failure("FIN_ALREADY_REVERSED", $"Journal entry '{original.JournalNumber}' has already been reversed.");
            }

            var flipped = original.Lines
                .Select(l => new JournalLineInput(l.AccountId, l.CreditAmount, l.DebitAmount, l.BranchId, l.CostCenterId, $"Reversal: {reason.Trim()}"))
                .ToList();

            return await PostJournalCoreAsync(
                tenantId, original.LegalEntityId, reversalDateUtc, original.CurrencyCode,
                $"Reversal of {original.JournalNumber}: {reason.Trim()}", "JOURNAL_REVERSAL", original.JournalNumber,
                flipped, trimmedIdem, correlationId, actor, original.Id, ct);
        }
        finally
        {
            leLock.Release();
        }
    }

    public async Task<Result<CashBankAccountRecord>> CreateCashBankAccountAsync(
        Guid tenantId, Guid legalEntityId, Guid glAccountId, string code, string name, string currencyCode, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || glAccountId == Guid.Empty)
        {
            return Result<CashBankAccountRecord>.Failure("FIN_INVALID_CASH_ACCOUNT", "TenantId, LegalEntityId, and GlAccountId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            return Result<CashBankAccountRecord>.Failure("FIN_INVALID_CASH_ACCOUNT", "Cash/Bank account code and name are required.");
        }

        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<CashBankAccountRecord>.Failure("FIN_INVALID_CURRENCY", "Currency code must be a valid 3-letter ISO-4217 code.");
        }

        var gl = await repository.GetAccountByIdAsync(tenantId, glAccountId, ct);
        if (gl is null || gl.LegalEntityId != legalEntityId || gl.AccountType != AccountType.Asset || !gl.IsActive || !gl.IsPostable)
        {
            return Result<CashBankAccountRecord>.Failure("FIN_INVALID_CASH_GL", "Cash/Bank account must link to an active postable Asset GL account.");
        }

        var cb = new CashBankAccountRecord(Guid.NewGuid(), tenantId, legalEntityId, glAccountId, code.Trim().ToUpperInvariant(), name.Trim(), normalizedCurrency, 0m, 0);
        await repository.SaveCashBankAsync(cb, ct);
        return Result<CashBankAccountRecord>.Success(cb);
    }

    public async Task<Result<SubledgerDocumentRecord>> RecordArInvoiceAsync(
        Guid tenantId, Guid legalEntityId, Guid customerId, Guid arControlAccountId, Guid revenueAccountId,
        string sourceDocNo, decimal totalAmount, string currencyCode, DateTimeOffset postingDateUtc,
        string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || customerId == Guid.Empty || arControlAccountId == Guid.Empty || revenueAccountId == Guid.Empty)
            return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_REFERENCE", "TenantId, LegalEntityId, CustomerId, and GL Account IDs must be non-empty GUIDs.");
        if (totalAmount <= 0m) return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_AMOUNT", "Amount must be > 0.");
        if (string.IsNullOrWhiteSpace(sourceDocNo)) return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_SOURCE_DOC", "Source document number is required.");
        if (string.IsNullOrWhiteSpace(idempotencyKey)) return Result<SubledgerDocumentRecord>.Failure("FIN_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_CURRENCY", "Currency code must be a valid 3-letter ISO-4217 code.");
        }

        var trimmedDocNo = sourceDocNo.Trim();
        var leLock = GetLegalEntityLock(tenantId, legalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var jvRes = await PostJournalCoreAsync(
                tenantId, legalEntityId, postingDateUtc, normalizedCurrency,
                $"AR Invoice {trimmedDocNo}", "AR_INVOICE", trimmedDocNo,
                [
                    new JournalLineInput(arControlAccountId, totalAmount, 0m, Memo: $"AR {trimmedDocNo}"),
                    new JournalLineInput(revenueAccountId, 0m, totalAmount, Memo: $"Revenue {trimmedDocNo}")
                ],
                idempotencyKey, correlationId, actor, null, ct);

            if (!jvRes.IsSuccess || jvRes.Value is null) return Result<SubledgerDocumentRecord>.Failure(jvRes.Error!.Code, jvRes.Error.Message);

            var existingDoc = await repository.GetSubledgerDocByJournalIdAsync(tenantId, jvRes.Value.Id, ct);
            if (existingDoc is not null)
            {
                return Result<SubledgerDocumentRecord>.Success(existingDoc);
            }

            var doc = new SubledgerDocumentRecord(Guid.NewGuid(), tenantId, legalEntityId, SubledgerKind.ArInvoice, customerId, arControlAccountId, trimmedDocNo, normalizedCurrency, totalAmount, 0m, jvRes.Value.Id, postingDateUtc, 0);
            await repository.SaveSubledgerDocAsync(doc, ct);
            return Result<SubledgerDocumentRecord>.Success(doc);
        }
        finally
        {
            leLock.Release();
        }
    }

    public async Task<Result<SubledgerDocumentRecord>> RecordApBillAsync(
        Guid tenantId, Guid legalEntityId, Guid supplierId, Guid apControlAccountId, Guid expenseOrClearingAccountId,
        string sourceDocNo, decimal totalAmount, string currencyCode, DateTimeOffset postingDateUtc,
        string idempotencyKey, string correlationId, string actor, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || legalEntityId == Guid.Empty || supplierId == Guid.Empty || apControlAccountId == Guid.Empty || expenseOrClearingAccountId == Guid.Empty)
            return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_REFERENCE", "TenantId, LegalEntityId, SupplierId, and GL Account IDs must be non-empty GUIDs.");
        if (totalAmount <= 0m) return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_AMOUNT", "Amount must be > 0.");
        if (string.IsNullOrWhiteSpace(sourceDocNo)) return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_SOURCE_DOC", "Source document number is required.");
        if (string.IsNullOrWhiteSpace(idempotencyKey)) return Result<SubledgerDocumentRecord>.Failure("FIN_IDEMPOTENCY_REQUIRED", "Idempotency-Key is required.");
        if (!TryNormalizeCurrencyCode(currencyCode, out var normalizedCurrency))
        {
            return Result<SubledgerDocumentRecord>.Failure("FIN_INVALID_CURRENCY", "Currency code must be a valid 3-letter ISO-4217 code.");
        }

        var trimmedDocNo = sourceDocNo.Trim();
        var leLock = GetLegalEntityLock(tenantId, legalEntityId);
        await leLock.WaitAsync(ct);
        try
        {
            var jvRes = await PostJournalCoreAsync(
                tenantId, legalEntityId, postingDateUtc, normalizedCurrency,
                $"AP Bill {trimmedDocNo}", "AP_BILL", trimmedDocNo,
                [
                    new JournalLineInput(expenseOrClearingAccountId, totalAmount, 0m, Memo: $"Expense/Clearing {trimmedDocNo}"),
                    new JournalLineInput(apControlAccountId, 0m, totalAmount, Memo: $"AP {trimmedDocNo}")
                ],
                idempotencyKey, correlationId, actor, null, ct);

            if (!jvRes.IsSuccess || jvRes.Value is null) return Result<SubledgerDocumentRecord>.Failure(jvRes.Error!.Code, jvRes.Error.Message);

            var existingDoc = await repository.GetSubledgerDocByJournalIdAsync(tenantId, jvRes.Value.Id, ct);
            if (existingDoc is not null)
            {
                return Result<SubledgerDocumentRecord>.Success(existingDoc);
            }

            var doc = new SubledgerDocumentRecord(Guid.NewGuid(), tenantId, legalEntityId, SubledgerKind.ApBill, supplierId, apControlAccountId, trimmedDocNo, normalizedCurrency, totalAmount, 0m, jvRes.Value.Id, postingDateUtc, 0);
            await repository.SaveSubledgerDocAsync(doc, ct);
            return Result<SubledgerDocumentRecord>.Success(doc);
        }
        finally
        {
            leLock.Release();
        }
    }

    public Task<SubledgerDocumentRecord?> GetSubledgerDocumentAsync(Guid tenantId, Guid subledgerDocumentId, CancellationToken ct = default) =>
        tenantId == Guid.Empty
            ? Task.FromResult<SubledgerDocumentRecord?>(null)
            : repository.GetSubledgerDocByIdAsync(tenantId, subledgerDocumentId, ct);

    public async Task<Result<SubledgerSettlementRecord>> PostSettlementAsync(
        Guid tenantId, Guid subledgerDocId, Guid cashBankAccountId, decimal amount, DateTimeOffset postingDateUtc,
        string idempotencyKey, string correlationId, string actor, CancellationToken ct = default, bool allowOverdraft = false)
    {
        if (tenantId == Guid.Empty || subledgerDocId == Guid.Empty || cashBankAccountId == Guid.Empty)
        {
            return Result<SubledgerSettlementRecord>.Failure("FIN_INVALID_SETTLEMENT", "TenantId, SubledgerDocumentId, and CashBankAccountId must be non-empty GUIDs.");
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey) || amount <= 0m)
        {
            return Result<SubledgerSettlementRecord>.Failure("FIN_INVALID_SETTLEMENT", "Idempotency-Key and positive amount are required.");
        }

        var trimmedIdem = IdempotencyKeyHelper.Derive(idempotencyKey, string.Empty);
        var docLock = GetDocLock(tenantId, subledgerDocId);
        await docLock.WaitAsync(ct);
        try
        {
            var existing = await repository.GetSettlementByIdempotencyAsync(tenantId, trimmedIdem, ct);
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

            if (!string.Equals(cb.CurrencyCode, doc.CurrencyCode, StringComparison.OrdinalIgnoreCase))
            {
                return Result<SubledgerSettlementRecord>.Failure("FIN_CURRENCY_MISMATCH",
                    $"Cash/Bank account currency '{cb.CurrencyCode}' does not match subledger document currency '{doc.CurrencyCode}'.");
            }

            // BUG-P2-10: Block AP cash/bank overdraft by default unless explicitly permitted by caller policy
            if (doc.Kind == SubledgerKind.ApBill && !allowOverdraft && cb.CurrentBalance < amount)
            {
                return Result<SubledgerSettlementRecord>.Failure("FIN_CASH_OVERDRAFT",
                    $"Insufficient balance in cash/bank account '{cb.Code}' (balance={cb.CurrentBalance}, payout={amount}). Set allowOverdraft=true only with explicit treasury approval.");
            }

            // AR Receipt: Dr Cash/Bank, Cr AR Control. AP Payment: Dr AP Control, Cr Cash/Bank.
            JournalLineInput[] lines = doc.Kind == SubledgerKind.ArInvoice
                ? [new JournalLineInput(cb.GlAccountId, amount, 0m, Memo: $"AR Receipt {doc.SourceDocNo}"), new JournalLineInput(doc.ControlAccountId, 0m, amount, Memo: $"Clear AR {doc.SourceDocNo}")]
                : [new JournalLineInput(doc.ControlAccountId, amount, 0m, Memo: $"Clear AP {doc.SourceDocNo}"), new JournalLineInput(cb.GlAccountId, 0m, amount, Memo: $"AP Payment {doc.SourceDocNo}")];

            var jvRes = await PostJournalAsync(
                tenantId, doc.LegalEntityId, postingDateUtc, doc.CurrencyCode,
                $"{(doc.Kind == SubledgerKind.ArInvoice ? "AR Receipt" : "AP Payment")} for {doc.SourceDocNo}",
                doc.Kind == SubledgerKind.ArInvoice ? "AR_RECEIPT" : "AP_PAYMENT",
                doc.SourceDocNo, lines, IdempotencyKeyHelper.Derive("jv", trimmedIdem), correlationId, actor, null, ct);

            if (!jvRes.IsSuccess || jvRes.Value is null) return Result<SubledgerSettlementRecord>.Failure(jvRes.Error!.Code, jvRes.Error.Message);

            var updatedDoc = doc with { SettledAmount = doc.SettledAmount + amount, Version = doc.Version + 1 };
            var cashDelta = doc.Kind == SubledgerKind.ArInvoice ? amount : -amount;
            var updatedCb = cb with { CurrentBalance = cb.CurrentBalance + cashDelta, Version = cb.Version + 1 };
            var settlement = new SubledgerSettlementRecord(Guid.NewGuid(), tenantId, doc.LegalEntityId, doc.Id, cb.Id, amount, jvRes.Value.Id, trimmedIdem, actor, clock.UtcNow);

            var docSaved = false;
            var cbSaved = false;
            try
            {
                await repository.SaveSubledgerDocAsync(updatedDoc, ct);
                docSaved = true;
                await repository.SaveCashBankAsync(updatedCb, ct);
                cbSaved = true;
                await repository.SaveSettlementAsync(settlement, ct);
                return Result<SubledgerSettlementRecord>.Success(settlement);
            }
            catch
            {
                if (cbSaved) await repository.SaveCashBankAsync(cb, CancellationToken.None);
                if (docSaved) await repository.SaveSubledgerDocAsync(doc, CancellationToken.None);
                throw;
            }
        }
        finally
        {
            docLock.Release();
        }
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
                var dr = g.Sum(x => x.DebitAmount);
                var cr = g.Sum(x => x.CreditAmount);
                if (!accounts.TryGetValue(g.Key, out var acc))
                {
                    return new TrialBalanceLine(g.Key, "UNKNOWN", "Unknown Account", AccountType.Asset, dr, cr, dr - cr);
                }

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

        var revenue = lines
            .Where(l => accounts.TryGetValue(l.AccountId, out var a) && a.AccountType == AccountType.Revenue)
            .Sum(l => l.CreditAmount - l.DebitAmount);
        var expense = lines
            .Where(l => accounts.TryGetValue(l.AccountId, out var a) && a.AccountType == AccountType.Expense)
            .Sum(l => l.DebitAmount - l.CreditAmount);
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
    public Task<IReadOnlyList<FiscalPeriodRecord>> ListPeriodsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) => repository.ListPeriodsAsync(tenantId, legalEntityId, ct);
    public Task<IReadOnlyList<JournalEntryRecord>> ListJournalsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default) => repository.ListJournalsAsync(tenantId, legalEntityId, ct);
}
