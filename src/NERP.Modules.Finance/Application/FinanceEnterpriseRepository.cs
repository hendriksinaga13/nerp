using System.Collections.Concurrent;
using NERP.Modules.Finance.Domain;
using NERP.Modules.Finance.Infrastructure;

namespace NERP.Modules.Finance.Application;

public interface IFinanceEnterpriseRepository
{
    // Wave FIN-1: Exchange Rates & FX Revaluation
    Task SaveExchangeRateAsync(ExchangeRateRecord rate, CancellationToken ct = default);
    Task<IReadOnlyList<ExchangeRateRecord>> ListExchangeRatesAsync(Guid tenantId, string? fromCurrency = null, string? toCurrency = null, CancellationToken ct = default);
    Task<FxRevaluationRunRecord?> FindFxRevaluationAsync(Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, string targetCurrency, CancellationToken ct = default);
    Task SaveFxRevaluationAsync(FxRevaluationRunRecord run, CancellationToken ct = default);
    Task<IReadOnlyList<FxRevaluationRunRecord>> ListFxRevaluationsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    // Wave FIN-2: Treasury — Bank Statements, Cash Transfers, Petty Cash
    Task<IReadOnlyList<CashBankAccountRecord>> ListCashBankAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SaveBankStatementAsync(BankStatementRecord statement, CancellationToken ct = default);
    Task<BankStatementRecord?> GetBankStatementByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<BankStatementRecord>> ListBankStatementsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SaveBankStatementLineAsync(BankStatementLineRecord line, CancellationToken ct = default);
    Task<BankStatementLineRecord?> GetBankStatementLineByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<BankStatementLineRecord>> ListBankStatementLinesAsync(Guid tenantId, Guid bankStatementId, CancellationToken ct = default);
    Task<bool> IsJournalLineMatchedAsync(Guid tenantId, Guid journalLineId, Guid? excludeLineId = null, CancellationToken ct = default);

    Task SaveCashTransferAsync(CashTransferRecord transfer, CancellationToken ct = default);
    Task<CashTransferRecord?> GetCashTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default);
    Task<IReadOnlyList<CashTransferRecord>> ListCashTransfersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    Task SavePettyCashVoucherAsync(PettyCashVoucherRecord voucher, CancellationToken ct = default);
    Task<PettyCashVoucherRecord?> GetPettyCashVoucherByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PettyCashVoucherRecord>> ListPettyCashVouchersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    // Wave FIN-3: Fixed Assets, Budgeting & Period Closing
    Task SaveAssetCategoryAsync(AssetCategoryRecord category, CancellationToken ct = default);
    Task<AssetCategoryRecord?> GetAssetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<AssetCategoryRecord>> ListAssetCategoriesAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    Task SaveFixedAssetAsync(FixedAssetRecord asset, CancellationToken ct = default);
    Task<FixedAssetRecord?> GetFixedAssetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<FixedAssetRecord>> ListFixedAssetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);

    Task SaveDepreciationScheduleAsync(AssetDepreciationScheduleRecord schedule, CancellationToken ct = default);
    Task<AssetDepreciationScheduleRecord?> FindDepreciationScheduleAsync(Guid tenantId, Guid fixedAssetId, Guid fiscalPeriodId, CancellationToken ct = default);
    Task<IReadOnlyList<AssetDepreciationScheduleRecord>> ListDepreciationSchedulesAsync(Guid tenantId, Guid? fixedAssetId = null, Guid? fiscalPeriodId = null, CancellationToken ct = default);

    Task SaveBudgetAsync(BudgetRecord budget, CancellationToken ct = default);
    Task<BudgetRecord?> GetBudgetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<BudgetRecord>> ListBudgetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
    Task SaveBudgetLineAsync(BudgetLineRecord line, CancellationToken ct = default);
    Task<IReadOnlyList<BudgetLineRecord>> ListBudgetLinesAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default);

    Task SavePeriodClosingChecklistAsync(PeriodClosingChecklistRecord checklist, CancellationToken ct = default);
    Task<PeriodClosingChecklistRecord?> FindPeriodClosingChecklistAsync(Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, CancellationToken ct = default);
    Task<IReadOnlyList<PeriodClosingChecklistRecord>> ListPeriodClosingChecklistsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default);
}

public sealed class InMemoryFinanceEnterpriseRepository(IFinanceRepository coreRepo) : IFinanceEnterpriseRepository
{
    private readonly ConcurrentDictionary<(Guid, Guid), ExchangeRateRecord> _rates = new();
    private readonly ConcurrentDictionary<(Guid, Guid), FxRevaluationRunRecord> _revals = new();
    private readonly ConcurrentDictionary<(Guid, Guid), BankStatementRecord> _stmts = new();
    private readonly ConcurrentDictionary<(Guid, Guid), BankStatementLineRecord> _stmtLines = new();
    private readonly ConcurrentDictionary<(Guid, Guid), CashTransferRecord> _transfers = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PettyCashVoucherRecord> _petty = new();
    private readonly ConcurrentDictionary<(Guid, Guid), AssetCategoryRecord> _assetCats = new();
    private readonly ConcurrentDictionary<(Guid, Guid), FixedAssetRecord> _assets = new();
    private readonly ConcurrentDictionary<(Guid, Guid), AssetDepreciationScheduleRecord> _depr = new();
    private readonly ConcurrentDictionary<(Guid, Guid), BudgetRecord> _budgets = new();
    private readonly ConcurrentDictionary<(Guid, Guid), BudgetLineRecord> _budgetLines = new();
    private readonly ConcurrentDictionary<(Guid, Guid), PeriodClosingChecklistRecord> _closings = new();

    public Task SaveExchangeRateAsync(ExchangeRateRecord rate, CancellationToken ct = default) { _rates[(rate.TenantId, rate.Id)] = rate; return Task.CompletedTask; }
    public Task<IReadOnlyList<ExchangeRateRecord>> ListExchangeRatesAsync(Guid tenantId, string? fromCurrency = null, string? toCurrency = null, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ExchangeRateRecord>>(_rates.Values
            .Where(x => x.TenantId == tenantId
                        && (string.IsNullOrWhiteSpace(fromCurrency) || x.FromCurrency.Equals(fromCurrency.Trim(), StringComparison.OrdinalIgnoreCase))
                        && (string.IsNullOrWhiteSpace(toCurrency) || x.ToCurrency.Equals(toCurrency.Trim(), StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(x => x.EffectiveDate).ToList());

    public Task<FxRevaluationRunRecord?> FindFxRevaluationAsync(Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, string targetCurrency, CancellationToken ct = default)
        => Task.FromResult(_revals.Values.FirstOrDefault(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.FiscalPeriodId == fiscalPeriodId && x.TargetCurrency.Equals(targetCurrency, StringComparison.OrdinalIgnoreCase)));
    public Task SaveFxRevaluationAsync(FxRevaluationRunRecord run, CancellationToken ct = default) { _revals[(run.TenantId, run.Id)] = run; return Task.CompletedTask; }
    public Task<IReadOnlyList<FxRevaluationRunRecord>> ListFxRevaluationsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<FxRevaluationRunRecord>>(_revals.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.ExecutedAtUtc).ToList());

    public Task<IReadOnlyList<CashBankAccountRecord>> ListCashBankAccountsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
    {
        if (coreRepo is InMemoryFinanceRepository im)
            return im.ListCashBankAccountsInternalAsync(tenantId, legalEntityId);
        return Task.FromResult<IReadOnlyList<CashBankAccountRecord>>([]);
    }

    public Task SaveBankStatementAsync(BankStatementRecord statement, CancellationToken ct = default) { _stmts[(statement.TenantId, statement.Id)] = statement; return Task.CompletedTask; }
    public Task<BankStatementRecord?> GetBankStatementByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_stmts.TryGetValue((tenantId, id), out var s) ? s : null);
    public Task<IReadOnlyList<BankStatementRecord>> ListBankStatementsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BankStatementRecord>>(_stmts.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.PeriodEnd).ToList());

    public Task SaveBankStatementLineAsync(BankStatementLineRecord line, CancellationToken ct = default) { _stmtLines[(line.TenantId, line.Id)] = line; return Task.CompletedTask; }
    public Task<BankStatementLineRecord?> GetBankStatementLineByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_stmtLines.TryGetValue((tenantId, id), out var l) ? l : null);
    public Task<IReadOnlyList<BankStatementLineRecord>> ListBankStatementLinesAsync(Guid tenantId, Guid bankStatementId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BankStatementLineRecord>>(_stmtLines.Values.Where(x => x.TenantId == tenantId && x.BankStatementId == bankStatementId).OrderBy(x => x.ValueDate).ToList());
    public Task<bool> IsJournalLineMatchedAsync(Guid tenantId, Guid journalLineId, Guid? excludeLineId = null, CancellationToken ct = default)
        => Task.FromResult(_stmtLines.Values.Any(x => x.TenantId == tenantId && x.MatchedJournalLineId == journalLineId && (!excludeLineId.HasValue || x.Id != excludeLineId.Value)));

    public Task SaveCashTransferAsync(CashTransferRecord transfer, CancellationToken ct = default) { _transfers[(transfer.TenantId, transfer.Id)] = transfer; return Task.CompletedTask; }
    public Task<CashTransferRecord?> GetCashTransferByIdempotencyAsync(Guid tenantId, string idempotencyKey, CancellationToken ct = default)
        => Task.FromResult(_transfers.Values.FirstOrDefault(x => x.TenantId == tenantId && x.IdempotencyKey == idempotencyKey));
    public Task<IReadOnlyList<CashTransferRecord>> ListCashTransfersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<CashTransferRecord>>(_transfers.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.CreatedAtUtc).ToList());

    public Task SavePettyCashVoucherAsync(PettyCashVoucherRecord voucher, CancellationToken ct = default) { _petty[(voucher.TenantId, voucher.Id)] = voucher; return Task.CompletedTask; }
    public Task<PettyCashVoucherRecord?> GetPettyCashVoucherByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_petty.TryGetValue((tenantId, id), out var v) ? v : null);
    public Task<IReadOnlyList<PettyCashVoucherRecord>> ListPettyCashVouchersAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PettyCashVoucherRecord>>(_petty.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.CreatedAtUtc).ToList());

    public Task SaveAssetCategoryAsync(AssetCategoryRecord category, CancellationToken ct = default) { _assetCats[(category.TenantId, category.Id)] = category; return Task.CompletedTask; }
    public Task<AssetCategoryRecord?> GetAssetCategoryByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_assetCats.TryGetValue((tenantId, id), out var c) ? c : null);
    public Task<IReadOnlyList<AssetCategoryRecord>> ListAssetCategoriesAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AssetCategoryRecord>>(_assetCats.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderBy(x => x.Code).ToList());

    public Task SaveFixedAssetAsync(FixedAssetRecord asset, CancellationToken ct = default) { _assets[(asset.TenantId, asset.Id)] = asset; return Task.CompletedTask; }
    public Task<FixedAssetRecord?> GetFixedAssetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_assets.TryGetValue((tenantId, id), out var a) ? a : null);
    public Task<IReadOnlyList<FixedAssetRecord>> ListFixedAssetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<FixedAssetRecord>>(_assets.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderBy(x => x.AssetCode).ToList());

    public Task SaveDepreciationScheduleAsync(AssetDepreciationScheduleRecord schedule, CancellationToken ct = default) { _depr[(schedule.TenantId, schedule.Id)] = schedule; return Task.CompletedTask; }
    public Task<AssetDepreciationScheduleRecord?> FindDepreciationScheduleAsync(Guid tenantId, Guid fixedAssetId, Guid fiscalPeriodId, CancellationToken ct = default)
        => Task.FromResult(_depr.Values.FirstOrDefault(x => x.TenantId == tenantId && x.FixedAssetId == fixedAssetId && x.FiscalPeriodId == fiscalPeriodId));
    public Task<IReadOnlyList<AssetDepreciationScheduleRecord>> ListDepreciationSchedulesAsync(Guid tenantId, Guid? fixedAssetId = null, Guid? fiscalPeriodId = null, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AssetDepreciationScheduleRecord>>(_depr.Values
            .Where(x => x.TenantId == tenantId && (!fixedAssetId.HasValue || x.FixedAssetId == fixedAssetId.Value) && (!fiscalPeriodId.HasValue || x.FiscalPeriodId == fiscalPeriodId.Value))
            .OrderByDescending(x => x.PostedAtUtc).ToList());

    public Task SaveBudgetAsync(BudgetRecord budget, CancellationToken ct = default) { _budgets[(budget.TenantId, budget.Id)] = budget; return Task.CompletedTask; }
    public Task<BudgetRecord?> GetBudgetByIdAsync(Guid tenantId, Guid id, CancellationToken ct = default)
        => Task.FromResult(_budgets.TryGetValue((tenantId, id), out var b) ? b : null);
    public Task<IReadOnlyList<BudgetRecord>> ListBudgetsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BudgetRecord>>(_budgets.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.FiscalYear).ToList());
    public Task SaveBudgetLineAsync(BudgetLineRecord line, CancellationToken ct = default) { _budgetLines[(line.TenantId, line.Id)] = line; return Task.CompletedTask; }
    public Task<IReadOnlyList<BudgetLineRecord>> ListBudgetLinesAsync(Guid tenantId, Guid budgetId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<BudgetLineRecord>>(_budgetLines.Values.Where(x => x.TenantId == tenantId && x.BudgetId == budgetId).ToList());

    public Task SavePeriodClosingChecklistAsync(PeriodClosingChecklistRecord checklist, CancellationToken ct = default) { _closings[(checklist.TenantId, checklist.Id)] = checklist; return Task.CompletedTask; }
    public Task<PeriodClosingChecklistRecord?> FindPeriodClosingChecklistAsync(Guid tenantId, Guid legalEntityId, Guid fiscalPeriodId, CancellationToken ct = default)
        => Task.FromResult(_closings.Values.FirstOrDefault(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId && x.FiscalPeriodId == fiscalPeriodId));
    public Task<IReadOnlyList<PeriodClosingChecklistRecord>> ListPeriodClosingChecklistsAsync(Guid tenantId, Guid legalEntityId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PeriodClosingChecklistRecord>>(_closings.Values.Where(x => x.TenantId == tenantId && x.LegalEntityId == legalEntityId).OrderByDescending(x => x.ClosedAtUtc).ToList());
}
