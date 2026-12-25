using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using NERP.Domain.Shared;
using NERP.Modules.Finance.Domain;

namespace NERP.Modules.Finance.Application;

public sealed record BankStatementLineInput(DateOnly ValueDate, string ReferenceNo, string Description, decimal Amount);

public sealed class FinanceEnterpriseService(
    IFinanceRepository coreRepo,
    IFinanceEnterpriseRepository repo,
    FinanceService financeService,
    IClock clock)
{
    // =========================================================================
    // Wave FIN-1: Multi-Currency, FX Revaluation (PSAK 10), Aging & Cash Flow (PSAK 2)
    // =========================================================================
    public async Task<Result<ExchangeRateRecord>> UpsertExchangeRateAsync(
        Guid tenantId, string fromCurrency, string toCurrency, ExchangeRateType rateType,
        DateOnly effectiveDate, decimal rate, CancellationToken ct = default)
    {
        if (rate <= 0m) return Result<ExchangeRateRecord>.Failure("VALIDATION_ERROR", "Exchange rate must be > 0.");
        var from = (fromCurrency ?? string.Empty).Trim().ToUpperInvariant();
        var to = (toCurrency ?? string.Empty).Trim().ToUpperInvariant();
        if (from.Length != 3 || to.Length != 3 || from == to)
            return Result<ExchangeRateRecord>.Failure("VALIDATION_ERROR", "Valid distinct 3-letter ISO currencies are required.");

        var record = new ExchangeRateRecord(
            Guid.NewGuid(), tenantId, from, to, rateType, effectiveDate,
            decimal.Round(rate, 8, MidpointRounding.AwayFromZero), clock.UtcNow);
        await repo.SaveExchangeRateAsync(record, ct);
        return Result<ExchangeRateRecord>.Success(record);
    }

    public Task<IReadOnlyList<ExchangeRateRecord>> ListExchangeRatesAsync(Guid tenantId, string? fromCurrency = null, string? toCurrency = null, CancellationToken ct = default)
        => repo.ListExchangeRatesAsync(tenantId, fromCurrency, toCurrency, ct);

    public async Task<Result<FxRevaluationRunRecord>> RunFxRevaluationAsync(
        Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, string targetCurrency,
        decimal bookedBaseRate, decimal closingRate, Guid fxGainLossAccountId, Guid targetMonetaryGlAccountId,
        string executedBy, string correlationId, CancellationToken ct = default)
    {
        if (closingRate <= 0m || bookedBaseRate <= 0m)
            return Result<FxRevaluationRunRecord>.Failure("VALIDATION_ERROR", "ClosingRate and BookedBaseRate must be > 0.");
        var curr = (targetCurrency ?? string.Empty).Trim().ToUpperInvariant();
        if (curr.Length != 3) return Result<FxRevaluationRunRecord>.Failure("VALIDATION_ERROR", "TargetCurrency must be 3-letter ISO.");

        var existing = await repo.FindFxRevaluationAsync(tenantId, legalEntityId, fiscalPeriodId, curr, ct);
        if (existing is not null)
            return Result<FxRevaluationRunRecord>.Failure("CONFLICT", $"FX revaluation for '{curr}' already executed for this fiscal period.");

        var period = await coreRepo.GetPeriodByIdAsync(tenantId, fiscalPeriodId, ct);
        if (period is null || period.LegalEntityId != legalEntityId)
            return Result<FxRevaluationRunRecord>.Failure("NOT_FOUND", "Fiscal period not found.");

        var cashBanks = (await repo.ListCashBankAccountsAsync(tenantId, legalEntityId, ct))
            .Where(c => c.CurrencyCode.Equals(curr, StringComparison.OrdinalIgnoreCase)).ToList();
        var arDocs = (await coreRepo.ListSubledgerDocsAsync(tenantId, legalEntityId, SubledgerKind.ArInvoice, null, ct))
            .Where(d => d.CurrencyCode.Equals(curr, StringComparison.OrdinalIgnoreCase) && d.OpenAmount > 0m).ToList();
        var apDocs = (await coreRepo.ListSubledgerDocsAsync(tenantId, legalEntityId, SubledgerKind.ApBill, null, ct))
            .Where(d => d.CurrencyCode.Equals(curr, StringComparison.OrdinalIgnoreCase) && d.OpenAmount > 0m).ToList();

        var netForeignMonetary = cashBanks.Sum(c => c.CurrentBalance) + arDocs.Sum(a => a.OpenAmount) - apDocs.Sum(p => p.OpenAmount);
        var gainLoss = decimal.Round(netForeignMonetary * (closingRate - bookedBaseRate), 4, MidpointRounding.AwayFromZero);

        Guid? journalId = null;
        if (gainLoss != 0m)
        {
            var absAmt = Math.Abs(gainLoss);
            JournalLineInput[] lines = gainLoss > 0m
                ? [new(targetMonetaryGlAccountId, absAmt, 0m, Memo: $"FX Reval Gain {curr}"), new(fxGainLossAccountId, 0m, absAmt, Memo: $"Unrealized FX Gain {curr}")]
                : [new(fxGainLossAccountId, absAmt, 0m, Memo: $"Unrealized FX Loss {curr}"), new(targetMonetaryGlAccountId, 0m, absAmt, Memo: $"FX Reval Loss {curr}")];

            var jRes = await financeService.PostJournalAsync(
                tenantId, legalEntityId, period.EndDateUtc, "IDR",
                $"PSAK 10 FX Revaluation {curr} @ {closingRate:N4} (Period {period.Code})",
                "FX_REVALUATION", $"{period.Code}:{curr}", lines,
                IdempotencyKeyHelper.Derive("fx-reval", $"{tenantId}:{legalEntityId}:{fiscalPeriodId}:{curr}"),
                correlationId, executedBy, ct: ct);
            if (!jRes.IsSuccess) return Result<FxRevaluationRunRecord>.Failure(jRes.Error!.Code, jRes.Error.Message);
            journalId = jRes.Value!.Id;
        }

        var run = new FxRevaluationRunRecord(
            Guid.NewGuid(), tenantId, legalEntityId, fiscalPeriodId, curr,
            decimal.Round(closingRate, 8, MidpointRounding.AwayFromZero), gainLoss, journalId, executedBy, clock.UtcNow);
        await repo.SaveFxRevaluationAsync(run, ct);
        return Result<FxRevaluationRunRecord>.Success(run);
    }

    public Task<IReadOnlyList<FxRevaluationRunRecord>> ListFxRevaluationsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListFxRevaluationsAsync(tenantId, legalEntityId, ct);

    public async Task<SubledgerAgingReport> GetSubledgerAgingAsync(
        Guid tenantId, Guid legalEntityId, SubledgerKind kind, DateOnly asOfDate, CancellationToken ct = default)
    {
        var docs = (await coreRepo.ListSubledgerDocsAsync(tenantId, legalEntityId, kind, null, ct))
            .Where(d => d.OpenAmount > 0m).ToList();

        decimal current = 0m, d1To30 = 0m, d31To60 = 0m, d61To90 = 0m, over90 = 0m;
        var details = new List<AgingBucketDto>(docs.Count);

        foreach (var doc in docs)
        {
            var due = doc.DueDate ?? DateOnly.FromDateTime(doc.PostedAtUtc.UtcDateTime);
            var daysPast = Math.Max(0, asOfDate.DayNumber - due.DayNumber);
            string bucket;
            if (daysPast <= 0) { bucket = "Current"; current += doc.OpenAmount; }
            else if (daysPast <= 30) { bucket = "1-30 Days"; d1To30 += doc.OpenAmount; }
            else if (daysPast <= 60) { bucket = "31-60 Days"; d31To60 += doc.OpenAmount; }
            else if (daysPast <= 90) { bucket = "61-90 Days"; d61To90 += doc.OpenAmount; }
            else { bucket = ">90 Days"; over90 += doc.OpenAmount; }

            details.Add(new AgingBucketDto(doc.Id, doc.SourceDocNo, doc.PartyId, doc.CurrencyCode, due, daysPast, bucket, doc.OpenAmount));
        }

        return new SubledgerAgingReport(
            tenantId, legalEntityId, kind, asOfDate,
            current, d1To30, d31To60, d61To90, over90, current + d1To30 + d31To60 + d61To90 + over90, details);
    }

    public async Task<CashFlowStatementReport> GetCashFlowStatementAsync(
        Guid tenantId, Guid legalEntityId, DateTimeOffset fromUtc, DateTimeOffset toUtc, CancellationToken ct = default)
    {
        var cashAccounts = await repo.ListCashBankAccountsAsync(tenantId, legalEntityId, ct);
        var cashGlIds = cashAccounts.Select(c => c.GlAccountId).ToHashSet();
        var journals = await coreRepo.ListJournalsAsync(tenantId, legalEntityId, ct);

        decimal operating = 0m, investing = 0m, financing = 0m, endingCash = 0m;
        foreach (var j in journals)
        {
            var cashDelta = j.Lines.Where(l => cashGlIds.Contains(l.AccountId)).Sum(l => l.DebitAmount - l.CreditAmount);
            if (j.PostingDateUtc <= toUtc) endingCash += cashDelta;
            if (j.PostingDateUtc < fromUtc || j.PostingDateUtc > toUtc || cashDelta == 0m) continue;

            var src = j.SourceDocType.ToUpperInvariant();
            if (src.Contains("ASSET", StringComparison.Ordinal) || src.Contains("INVEST", StringComparison.Ordinal))
                investing += cashDelta;
            else if (src.Contains("LOAN", StringComparison.Ordinal) || src.Contains("EQUITY", StringComparison.Ordinal) || src.Contains("DIVIDEND", StringComparison.Ordinal))
                financing += cashDelta;
            else
                operating += cashDelta;
        }

        return new CashFlowStatementReport(
            tenantId, legalEntityId, fromUtc, toUtc,
            operating, investing, financing, operating + investing + financing, endingCash);
    }

    // =========================================================================
    // Wave FIN-2: Treasury — Bank Reconciliation, Cash Transfers & Petty Cash SoD
    // =========================================================================
    public Task<IReadOnlyList<CashBankAccountRecord>> ListCashBankAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListCashBankAccountsAsync(tenantId, legalEntityId, ct);

    public async Task<Result<(BankStatementRecord Statement, IReadOnlyList<BankStatementLineRecord> Lines)>> ImportBankStatementAsync(
        Guid tenantId, Guid legalEntityId, Guid cashBankAccountId, string statementNo,
        DateOnly periodStart, DateOnly periodEnd, decimal openingBalance, decimal closingBalance,
        IReadOnlyList<BankStatementLineInput> lines, CancellationToken ct = default)
    {
        if (periodEnd < periodStart) return Result<(BankStatementRecord, IReadOnlyList<BankStatementLineRecord>)>.Failure("VALIDATION_ERROR", "PeriodEnd must be >= PeriodStart.");
        if (string.IsNullOrWhiteSpace(statementNo)) return Result<(BankStatementRecord, IReadOnlyList<BankStatementLineRecord>)>.Failure("VALIDATION_ERROR", "StatementNo is required.");
        if (lines.Count == 0) return Result<(BankStatementRecord, IReadOnlyList<BankStatementLineRecord>)>.Failure("VALIDATION_ERROR", "At least one statement line is required.");

        var cb = await coreRepo.GetCashBankByIdAsync(tenantId, cashBankAccountId, ct);
        if (cb is null || cb.LegalEntityId != legalEntityId)
            return Result<(BankStatementRecord, IReadOnlyList<BankStatementLineRecord>)>.Failure("NOT_FOUND", "Cash/Bank account not found.");

        var stmt = new BankStatementRecord(
            Guid.NewGuid(), tenantId, legalEntityId, cashBankAccountId, statementNo.Trim().ToUpperInvariant(),
            periodStart, periodEnd, decimal.Round(openingBalance, 4, MidpointRounding.AwayFromZero),
            decimal.Round(closingBalance, 4, MidpointRounding.AwayFromZero), BankStatementStatus.Imported, clock.UtcNow);
        await repo.SaveBankStatementAsync(stmt, ct);

        var savedLines = new List<BankStatementLineRecord>(lines.Count);
        foreach (var l in lines)
        {
            var rec = new BankStatementLineRecord(
                Guid.NewGuid(), tenantId, stmt.Id, l.ValueDate, l.ReferenceNo.Trim(), l.Description.Trim(),
                decimal.Round(l.Amount, 4, MidpointRounding.AwayFromZero), BankLineMatchStatus.Unmatched, null);
            await repo.SaveBankStatementLineAsync(rec, ct);
            savedLines.Add(rec);
        }

        return Result<(BankStatementRecord, IReadOnlyList<BankStatementLineRecord>)>.Success((stmt, savedLines));
    }

    public Task<IReadOnlyList<BankStatementRecord>> ListBankStatementsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListBankStatementsAsync(tenantId, legalEntityId, ct);

    public Task<IReadOnlyList<BankStatementLineRecord>> ListBankStatementLinesAsync(Guid tenantId, Guid bankStatementId, CancellationToken ct = default)
        => repo.ListBankStatementLinesAsync(tenantId, bankStatementId, ct);

    public async Task<Result<BankStatementLineRecord>> MatchBankStatementLineAsync(
        Guid tenantId, Guid statementLineId, Guid journalLineId, CancellationToken ct = default)
    {
        var line = await repo.GetBankStatementLineByIdAsync(tenantId, statementLineId, ct);
        if (line is null) return Result<BankStatementLineRecord>.Failure("NOT_FOUND", "Bank statement line not found.");

        if (await repo.IsJournalLineMatchedAsync(tenantId, journalLineId, statementLineId, ct))
            return Result<BankStatementLineRecord>.Failure("FIN_BANK_LINE_ALREADY_MATCHED", "Journal line is already matched to another bank statement line (1-to-1 invariant).");

        var updated = line with { MatchStatus = BankLineMatchStatus.Reconciled, MatchedJournalLineId = journalLineId };
        await repo.SaveBankStatementLineAsync(updated, ct);

        var stmt = await repo.GetBankStatementByIdAsync(tenantId, line.BankStatementId, ct);
        if (stmt is not null)
        {
            var allLines = await repo.ListBankStatementLinesAsync(tenantId, stmt.Id, ct);
            var sumLines = allLines.Sum(x => x.Amount);
            if (allLines.All(x => x.MatchStatus == BankLineMatchStatus.Reconciled) && stmt.OpeningBalance + sumLines == stmt.ClosingBalance)
                await repo.SaveBankStatementAsync(stmt with { Status = BankStatementStatus.Reconciled }, ct);
        }

        return Result<BankStatementLineRecord>.Success(updated);
    }

    public async Task<Result<CashTransferRecord>> PostCashTransferAsync(
        Guid tenantId, Guid legalEntityId, string transferNo, Guid fromCashBankId, Guid toCashBankId,
        decimal sourceAmount, decimal fxRate, DateTimeOffset postingDateUtc, bool allowOverdraft,
        string idempotencyKey, string correlationId, string createdBy, CancellationToken ct = default)
    {
        if (fromCashBankId == toCashBankId)
            return Result<CashTransferRecord>.Failure("VALIDATION_ERROR", "Source and destination cash/bank accounts must be different.");
        if (sourceAmount <= 0m || fxRate <= 0m)
            return Result<CashTransferRecord>.Failure("VALIDATION_ERROR", "SourceAmount and FxRate must be > 0.");

        var safeIdem = IdempotencyKeyHelper.Derive("cash-xfer", idempotencyKey);
        var existing = await repo.GetCashTransferByIdempotencyAsync(tenantId, safeIdem, ct);
        if (existing is not null) return Result<CashTransferRecord>.Success(existing);

        var fromCb = await coreRepo.GetCashBankByIdAsync(tenantId, fromCashBankId, ct);
        var toCb = await coreRepo.GetCashBankByIdAsync(tenantId, toCashBankId, ct);
        if (fromCb is null || toCb is null || fromCb.LegalEntityId != legalEntityId || toCb.LegalEntityId != legalEntityId)
            return Result<CashTransferRecord>.Failure("NOT_FOUND", "Cash/Bank account not found.");
        if (!allowOverdraft && fromCb.CurrentBalance < sourceAmount)
            return Result<CashTransferRecord>.Failure("FIN_CASH_OVERDRAFT", $"Insufficient balance in '{fromCb.Code}'.");

        var targetAmount = decimal.Round(sourceAmount * fxRate, 4, MidpointRounding.AwayFromZero);
        var jRes = await financeService.PostJournalAsync(
            tenantId, legalEntityId, postingDateUtc, toCb.CurrencyCode,
            $"Inter-Account Cash Transfer {transferNo}: {fromCb.Code} -> {toCb.Code}",
            "CASH_TRANSFER", transferNo,
            [new(toCb.GlAccountId, targetAmount, 0m, Memo: $"Transfer in {toCb.Code}"), new(fromCb.GlAccountId, 0m, targetAmount, Memo: $"Transfer out {fromCb.Code}")],
            safeIdem, correlationId, createdBy, ct: ct);
        if (!jRes.IsSuccess) return Result<CashTransferRecord>.Failure(jRes.Error!.Code, jRes.Error.Message);

        await coreRepo.SaveCashBankAsync(fromCb with { CurrentBalance = fromCb.CurrentBalance - sourceAmount, Version = fromCb.Version + 1 }, ct);
        await coreRepo.SaveCashBankAsync(toCb with { CurrentBalance = toCb.CurrentBalance + targetAmount, Version = toCb.Version + 1 }, ct);

        var transfer = new CashTransferRecord(
            Guid.NewGuid(), tenantId, legalEntityId, transferNo.Trim().ToUpperInvariant(),
            fromCashBankId, toCashBankId, decimal.Round(sourceAmount, 4, MidpointRounding.AwayFromZero),
            targetAmount, decimal.Round(fxRate, 8, MidpointRounding.AwayFromZero),
            jRes.Value!.Id, CashTransferStatus.Posted, safeIdem, createdBy, clock.UtcNow);
        await repo.SaveCashTransferAsync(transfer, ct);
        return Result<CashTransferRecord>.Success(transfer);
    }

    public Task<IReadOnlyList<CashTransferRecord>> ListCashTransfersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListCashTransfersAsync(tenantId, legalEntityId, ct);

    public async Task<Result<PettyCashVoucherRecord>> CreatePettyCashVoucherAsync(
        Guid tenantId, Guid legalEntityId, Guid cashBankAccountId, Guid expenseAccountId, Guid? costCenterId,
        string voucherNo, DateOnly voucherDate, decimal amount, string description, string requestedBy, CancellationToken ct = default)
    {
        if (amount <= 0m) return Result<PettyCashVoucherRecord>.Failure("VALIDATION_ERROR", "Voucher amount must be > 0.");
        if (string.IsNullOrWhiteSpace(voucherNo) || string.IsNullOrWhiteSpace(description))
            return Result<PettyCashVoucherRecord>.Failure("VALIDATION_ERROR", "VoucherNo and Description are required.");

        var cb = await coreRepo.GetCashBankByIdAsync(tenantId, cashBankAccountId, ct);
        if (cb is null || cb.LegalEntityId != legalEntityId)
            return Result<PettyCashVoucherRecord>.Failure("NOT_FOUND", "Petty cash account not found.");

        var voucher = new PettyCashVoucherRecord(
            Guid.NewGuid(), tenantId, legalEntityId, cashBankAccountId, expenseAccountId, costCenterId,
            voucherNo.Trim().ToUpperInvariant(), voucherDate, decimal.Round(amount, 4, MidpointRounding.AwayFromZero),
            description.Trim(), PettyCashStatus.Draft, null, requestedBy, null, clock.UtcNow);
        await repo.SavePettyCashVoucherAsync(voucher, ct);
        return Result<PettyCashVoucherRecord>.Success(voucher);
    }

    public async Task<Result<PettyCashVoucherRecord>> ApproveAndPostPettyCashAsync(
        Guid tenantId, Guid voucherId, bool allowOverdraft, string approvedBy, string correlationId, CancellationToken ct = default)
    {
        var voucher = await repo.GetPettyCashVoucherByIdAsync(tenantId, voucherId, ct);
        if (voucher is null) return Result<PettyCashVoucherRecord>.Failure("NOT_FOUND", "Petty cash voucher not found.");
        if (voucher.Status != PettyCashStatus.Draft)
            return Result<PettyCashVoucherRecord>.Failure("CONFLICT", $"Voucher is already in status '{voucher.Status}'.");
        if (string.Equals(voucher.RequestedBy, approvedBy, StringComparison.OrdinalIgnoreCase))
            return Result<PettyCashVoucherRecord>.Failure("FIN_SOD_VIOLATION", "Segregation of Duties: approver cannot approve their own petty cash voucher.");

        var cb = await coreRepo.GetCashBankByIdAsync(tenantId, voucher.CashBankAccountId, ct);
        if (cb is null) return Result<PettyCashVoucherRecord>.Failure("NOT_FOUND", "Cash/Bank account not found.");
        if (!allowOverdraft && cb.CurrentBalance < voucher.Amount)
            return Result<PettyCashVoucherRecord>.Failure("FIN_CASH_OVERDRAFT", $"Insufficient petty cash balance in '{cb.Code}'.");

        var postDate = new DateTimeOffset(voucher.VoucherDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var jRes = await financeService.PostJournalAsync(
            tenantId, voucher.LegalEntityId, postDate, cb.CurrencyCode,
            $"Petty Cash {voucher.VoucherNo}: {voucher.Description}",
            "PETTY_CASH", voucher.VoucherNo,
            [new(voucher.ExpenseAccountId, voucher.Amount, 0m, CostCenterId: voucher.CostCenterId, Memo: voucher.Description), new(cb.GlAccountId, 0m, voucher.Amount, Memo: $"Petty Cash {cb.Code}")],
            IdempotencyKeyHelper.Derive("petty-cash", voucher.Id.ToString()), correlationId, approvedBy, ct: ct);
        if (!jRes.IsSuccess) return Result<PettyCashVoucherRecord>.Failure(jRes.Error!.Code, jRes.Error.Message);

        await coreRepo.SaveCashBankAsync(cb with { CurrentBalance = cb.CurrentBalance - voucher.Amount, Version = cb.Version + 1 }, ct);
        var posted = voucher with { Status = PettyCashStatus.Posted, JournalEntryId = jRes.Value!.Id, ApprovedBy = approvedBy };
        await repo.SavePettyCashVoucherAsync(posted, ct);
        return Result<PettyCashVoucherRecord>.Success(posted);
    }

    public Task<IReadOnlyList<PettyCashVoucherRecord>> ListPettyCashVouchersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListPettyCashVouchersAsync(tenantId, legalEntityId, ct);

    // =========================================================================
    // Wave FIN-3: Fixed Assets (PSAK 16), Monthly Depreciation, Budgeting & Closing
    // =========================================================================
    public async Task<Result<AssetCategoryRecord>> CreateAssetCategoryAsync(
        Guid tenantId, Guid legalEntityId, string code, string name, DepreciationMethod method,
        int usefulLifeMonths, Guid assetAccountId, Guid accumDeprAccountId, Guid deprExpenseAccountId, CancellationToken ct = default)
    {
        if (usefulLifeMonths <= 0) return Result<AssetCategoryRecord>.Failure("VALIDATION_ERROR", "UsefulLifeMonths must be > 0.");
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<AssetCategoryRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");

        var cat = new AssetCategoryRecord(
            Guid.NewGuid(), tenantId, legalEntityId, code.Trim().ToUpperInvariant(), name.Trim(),
            method, usefulLifeMonths, assetAccountId, accumDeprAccountId, deprExpenseAccountId);
        await repo.SaveAssetCategoryAsync(cat, ct);
        return Result<AssetCategoryRecord>.Success(cat);
    }

    public Task<IReadOnlyList<AssetCategoryRecord>> ListAssetCategoriesAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListAssetCategoriesAsync(tenantId, legalEntityId, ct);

    public async Task<Result<FixedAssetRecord>> RegisterFixedAssetAsync(
        Guid tenantId, Guid legalEntityId, Guid categoryId, Guid? branchId, Guid? costCenterId,
        string assetCode, string name, DateOnly acquisitionDate, decimal acquisitionCost, decimal salvageValue, CancellationToken ct = default)
    {
        if (acquisitionCost <= 0m || salvageValue < 0m || salvageValue > acquisitionCost)
            return Result<FixedAssetRecord>.Failure("VALIDATION_ERROR", "AcquisitionCost must be > 0 and 0 <= SalvageValue <= AcquisitionCost.");
        var cat = await repo.GetAssetCategoryByIdAsync(tenantId, categoryId, ct);
        if (cat is null || cat.LegalEntityId != legalEntityId)
            return Result<FixedAssetRecord>.Failure("NOT_FOUND", "Asset category not found.");

        var asset = new FixedAssetRecord(
            Guid.NewGuid(), tenantId, legalEntityId, categoryId, branchId, costCenterId,
            assetCode.Trim().ToUpperInvariant(), name.Trim(), acquisitionDate,
            decimal.Round(acquisitionCost, 4, MidpointRounding.AwayFromZero),
            decimal.Round(salvageValue, 4, MidpointRounding.AwayFromZero),
            0m, FixedAssetStatus.Active, 0);
        await repo.SaveFixedAssetAsync(asset, ct);
        return Result<FixedAssetRecord>.Success(asset);
    }

    public Task<IReadOnlyList<FixedAssetRecord>> ListFixedAssetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListFixedAssetsAsync(tenantId, legalEntityId, ct);

    public async Task<Result<IReadOnlyList<AssetDepreciationScheduleRecord>>> RunMonthlyDepreciationAsync(
        Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, string postedBy, string correlationId, CancellationToken ct = default)
    {
        var period = await coreRepo.GetPeriodByIdAsync(tenantId, fiscalPeriodId, ct);
        if (period is null || period.LegalEntityId != legalEntityId)
            return Result<IReadOnlyList<AssetDepreciationScheduleRecord>>.Failure("NOT_FOUND", "Fiscal period not found.");

        var assets = (await repo.ListFixedAssetsAsync(tenantId, legalEntityId, ct))
            .Where(a => a.Status == FixedAssetStatus.Active).ToList();
        var results = new List<AssetDepreciationScheduleRecord>();

        foreach (var asset in assets)
        {
            var existing = await repo.FindDepreciationScheduleAsync(tenantId, asset.Id, fiscalPeriodId, ct);
            if (existing is not null) { results.Add(existing); continue; }

            var cat = await repo.GetAssetCategoryByIdAsync(tenantId, asset.CategoryId, ct);
            if (cat is null) continue;

            var depreciableBase = asset.AcquisitionCost - asset.SalvageValue;
            var remaining = depreciableBase - asset.AccumulatedDepreciation;
            if (remaining <= 0m) continue;

            var rawMonthly = cat.DepreciationMethod == DepreciationMethod.StraightLine
                ? decimal.Round(depreciableBase / cat.UsefulLifeMonths, 4, MidpointRounding.AwayFromZero)
                : decimal.Round(asset.NetBookValue * (2m / cat.UsefulLifeMonths), 4, MidpointRounding.AwayFromZero);

            var deprAmt = Math.Min(remaining, Math.Max(0m, rawMonthly));
            if (deprAmt <= 0m) continue;

            var jRes = await financeService.PostJournalAsync(
                tenantId, legalEntityId, period.EndDateUtc, "IDR",
                $"PSAK 16 Monthly Depreciation {asset.AssetCode} ({period.Code})",
                "FIXED_ASSET_DEPRECIATION", $"{asset.AssetCode}:{period.Code}",
                [new(cat.DeprExpenseAccountId, deprAmt, 0m, asset.BranchId, asset.CostCenterId, $"Depr {asset.AssetCode}"), new(cat.AccumDeprAccountId, 0m, deprAmt, asset.BranchId, asset.CostCenterId, $"Accum Depr {asset.AssetCode}")],
                IdempotencyKeyHelper.Derive("fa-depr", $"{asset.Id}:{fiscalPeriodId}"),
                correlationId, postedBy, ct: ct);
            if (!jRes.IsSuccess) return Result<IReadOnlyList<AssetDepreciationScheduleRecord>>.Failure(jRes.Error!.Code, jRes.Error.Message);

            var newAccum = asset.AccumulatedDepreciation + deprAmt;
            var newStatus = newAccum >= depreciableBase ? FixedAssetStatus.FullyDepreciated : FixedAssetStatus.Active;
            await repo.SaveFixedAssetAsync(asset with { AccumulatedDepreciation = newAccum, Status = newStatus, Version = asset.Version + 1 }, ct);

            var sched = new AssetDepreciationScheduleRecord(
                Guid.NewGuid(), tenantId, asset.Id, fiscalPeriodId, deprAmt,
                asset.AcquisitionCost - newAccum, DepreciationScheduleStatus.Posted, jRes.Value!.Id, clock.UtcNow);
            await repo.SaveDepreciationScheduleAsync(sched, ct);
            results.Add(sched);
        }

        return Result<IReadOnlyList<AssetDepreciationScheduleRecord>>.Success(results);
    }

    public async Task<Result<BudgetRecord>> CreateBudgetAsync(
        Guid tenantId, Guid legalEntityId, int fiscalYear, string code, string name, string createdBy, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<BudgetRecord>.Failure("VALIDATION_ERROR", "Code and Name are required.");
        var budget = new BudgetRecord(Guid.NewGuid(), tenantId, legalEntityId, fiscalYear, code.Trim().ToUpperInvariant(), name.Trim(), BudgetStatus.Draft, createdBy, null, clock.UtcNow);
        await repo.SaveBudgetAsync(budget, ct);
        return Result<BudgetRecord>.Success(budget);
    }

    public async Task<Result<BudgetRecord>> ApproveBudgetAsync(Guid tenantId, Guid budgetId, string approvedBy, CancellationToken ct = default)
    {
        var budget = await repo.GetBudgetByIdAsync(tenantId, budgetId, ct);
        if (budget is null) return Result<BudgetRecord>.Failure("NOT_FOUND", "Budget not found.");
        if (string.Equals(budget.CreatedBy, approvedBy, StringComparison.OrdinalIgnoreCase))
            return Result<BudgetRecord>.Failure("FIN_SOD_VIOLATION", "Segregation of Duties: creator cannot approve their own budget.");
        var approved = budget with { Status = BudgetStatus.Approved, ApprovedBy = approvedBy };
        await repo.SaveBudgetAsync(approved, ct);
        return Result<BudgetRecord>.Success(approved);
    }

    public async Task<Result<BudgetLineRecord>> AddBudgetLineAsync(
        Guid tenantId, Guid budgetId, Guid accountId, Guid fiscalPeriodId, Guid? costCenterId, Guid? branchId, decimal budgetAmount, CancellationToken ct = default)
    {
        if (budgetAmount < 0m) return Result<BudgetLineRecord>.Failure("VALIDATION_ERROR", "BudgetAmount must be >= 0.");
        var budget = await repo.GetBudgetByIdAsync(tenantId, budgetId, ct);
        if (budget is null) return Result<BudgetLineRecord>.Failure("NOT_FOUND", "Budget not found.");
        var line = new BudgetLineRecord(Guid.NewGuid(), tenantId, budgetId, accountId, costCenterId, fiscalPeriodId, branchId, decimal.Round(budgetAmount, 4, MidpointRounding.AwayFromZero), 0m, 0m);
        await repo.SaveBudgetLineAsync(line, ct);
        return Result<BudgetLineRecord>.Success(line);
    }

    public Task<IReadOnlyList<BudgetRecord>> ListBudgetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListBudgetsAsync(tenantId, legalEntityId, ct);

    public async Task<Result<BudgetVsActualReport>> GetBudgetVsActualAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default)
    {
        var budget = await repo.GetBudgetByIdAsync(tenantId, budgetId, ct);
        if (budget is null) return Result<BudgetVsActualReport>.Failure("NOT_FOUND", "Budget not found.");

        var bLines = await repo.ListBudgetLinesAsync(tenantId, budgetId, ct);
        var accounts = (await coreRepo.ListAccountsAsync(tenantId, budget.LegalEntityId, ct)).ToDictionary(a => a.Id);
        var journals = await coreRepo.ListJournalsAsync(tenantId, budget.LegalEntityId, ct);

        var outLines = new List<BudgetVsActualLineDto>(bLines.Count);
        foreach (var bl in bLines)
        {
            accounts.TryGetValue(bl.AccountId, out var acc);
            var actual = journals
                .Where(j => j.FiscalPeriodId == bl.FiscalPeriodId)
                .SelectMany(j => j.Lines)
                .Where(l => l.AccountId == bl.AccountId
                            && (!bl.CostCenterId.HasValue || l.CostCenterId == bl.CostCenterId.Value)
                            && (!bl.BranchId.HasValue || l.BranchId == bl.BranchId.Value))
                .Sum(l => acc?.AccountType == AccountType.Revenue ? (l.CreditAmount - l.DebitAmount) : (l.DebitAmount - l.CreditAmount));

            var variance = bl.BudgetAmount - actual;
            var utilPct = bl.BudgetAmount > 0m ? decimal.Round((actual / bl.BudgetAmount) * 100m, 2, MidpointRounding.AwayFromZero) : 0m;
            outLines.Add(new BudgetVsActualLineDto(bl.AccountId, acc?.Code ?? "", acc?.Name ?? "", bl.FiscalPeriodId, bl.CostCenterId, bl.BudgetAmount, actual, variance, utilPct));
        }

        var totBudget = outLines.Sum(x => x.BudgetAmount);
        var totActual = outLines.Sum(x => x.ActualAmount);
        return Result<BudgetVsActualReport>.Success(new BudgetVsActualReport(
            tenantId, budget.LegalEntityId, budget.Id, budget.FiscalYear, totBudget, totActual, totBudget - totActual, outLines));
    }

    public async Task<Result<PeriodClosingChecklistRecord>> ExecutePeriodClosingAsync(
        Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, bool isYearEnd, Guid? retainedEarningsAccountId,
        bool subledgerReconciled, bool bankReconciled, bool depreciationPosted, bool fxRevalued,
        string closedBy, string correlationId, CancellationToken ct = default)
    {
        var period = await coreRepo.GetPeriodByIdAsync(tenantId, fiscalPeriodId, ct);
        if (period is null || period.LegalEntityId != legalEntityId)
            return Result<PeriodClosingChecklistRecord>.Failure("NOT_FOUND", "Fiscal period not found.");
        if (period.Status == FiscalPeriodStatus.Locked)
            return Result<PeriodClosingChecklistRecord>.Failure("CONFLICT", "Fiscal period is already permanently LOCKED.");

        Guid? closingJournalId = null;
        if (isYearEnd)
        {
            if (!retainedEarningsAccountId.HasValue)
                return Result<PeriodClosingChecklistRecord>.Failure("VALIDATION_ERROR", "RetainedEarningsAccountId is required for Year-End Closing.");

            var tb = await financeService.GetTrialBalanceAsync(tenantId, legalEntityId, period.EndDateUtc, ct);
            var revExpLines = tb.Lines.Where(l => (l.AccountType == AccountType.Revenue || l.AccountType == AccountType.Expense) && l.NetBalance != 0m).ToList();
            if (revExpLines.Count > 0)
            {
                var jLines = new List<JournalLineInput>();
                decimal netIncome = 0m;
                foreach (var l in revExpLines)
                {
                    if (l.AccountType == AccountType.Revenue)
                    {
                        if (l.NetBalance > 0m) { jLines.Add(new(l.AccountId, l.NetBalance, 0m, Memo: $"Year-End Close {l.AccountCode}")); netIncome += l.NetBalance; }
                        else { var abs = Math.Abs(l.NetBalance); jLines.Add(new(l.AccountId, 0m, abs, Memo: $"Year-End Close {l.AccountCode}")); netIncome -= abs; }
                    }
                    else
                    {
                        if (l.NetBalance > 0m) { jLines.Add(new(l.AccountId, 0m, l.NetBalance, Memo: $"Year-End Close {l.AccountCode}")); netIncome -= l.NetBalance; }
                        else { var abs = Math.Abs(l.NetBalance); jLines.Add(new(l.AccountId, abs, 0m, Memo: $"Year-End Close {l.AccountCode}")); netIncome += abs; }
                    }
                }
                if (netIncome > 0m) jLines.Add(new(retainedEarningsAccountId.Value, 0m, netIncome, Memo: "Transfer Net Income to Retained Earnings"));
                else if (netIncome < 0m) jLines.Add(new(retainedEarningsAccountId.Value, Math.Abs(netIncome), 0m, Memo: "Transfer Net Loss to Retained Earnings"));

                var jRes = await financeService.PostJournalAsync(
                    tenantId, legalEntityId, period.EndDateUtc, "IDR",
                    $"Year-End Retained Earnings Closing ({period.Code})",
                    "YEAR_END_CLOSING", period.Code, jLines,
                    IdempotencyKeyHelper.Derive("year-end-close", $"{tenantId}:{legalEntityId}:{fiscalPeriodId}"),
                    correlationId, closedBy, ct: ct);
                if (!jRes.IsSuccess) return Result<PeriodClosingChecklistRecord>.Failure(jRes.Error!.Code, jRes.Error.Message);
                closingJournalId = jRes.Value!.Id;
            }
        }

        var bs = await financeService.GetBalanceSheetAsync(tenantId, legalEntityId, period.EndDateUtc, ct);
        var pnl = await financeService.GetProfitAndLossAsync(tenantId, legalEntityId, period.StartDateUtc, period.EndDateUtc, ct);
        var canonical = string.Create(CultureInfo.InvariantCulture,
            $"{tenantId}|{legalEntityId}|{period.Code}|A:{bs.TotalAssets:F4}|L:{bs.TotalLiabilities:F4}|E:{bs.TotalEquity:F4}|R:{pnl.TotalRevenue:F4}|X:{pnl.TotalExpense:F4}|NI:{pnl.NetIncome:F4}");
        var sha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();

        if (period.Status == FiscalPeriodStatus.Open)
        {
            var closeRes = await financeService.ClosePeriodAsync(tenantId, fiscalPeriodId, ct);
            if (!closeRes.IsSuccess) return Result<PeriodClosingChecklistRecord>.Failure(closeRes.Error!.Code, closeRes.Error.Message);
        }

        var lockRes = await financeService.LockPeriodAsync(tenantId, fiscalPeriodId, $"Period Closing Checklist executed by {closedBy}", ct);
        if (!lockRes.IsSuccess) return Result<PeriodClosingChecklistRecord>.Failure(lockRes.Error!.Code, lockRes.Error.Message);

        var checklist = new PeriodClosingChecklistRecord(
            Guid.NewGuid(), tenantId, legalEntityId, fiscalPeriodId,
            subledgerReconciled, bankReconciled, depreciationPosted, fxRevalued,
            closingJournalId, sha, closedBy, clock.UtcNow);
        await repo.SavePeriodClosingChecklistAsync(checklist, ct);
        return Result<PeriodClosingChecklistRecord>.Success(checklist);
    }

    public Task<IReadOnlyList<PeriodClosingChecklistRecord>> ListPeriodClosingChecklistsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => repo.ListPeriodClosingChecklistsAsync(tenantId, legalEntityId, ct);
}
