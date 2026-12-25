using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace NERP.Desktop.Core.Services;

public sealed partial class NerpDesktopApiClient
{
    private Task<ApiCallResult<JsonElement>> FinSendAsync(HttpMethod method, string path, object? body = null, CancellationToken ct = default)
        => HrSendAsync(method, path, body, ct);

    public async Task<ApiCallResult<IReadOnlyList<FinExchangeRateDto>>> ListFinanceExchangeRatesAsync(CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, "/api/v1/finance/exchange-rates", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new FinExchangeRateDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("fromCurrency").GetString() ?? "",
            e.GetProperty("toCurrency").GetString() ?? "", e.GetProperty("rateType").ToString(),
            e.GetProperty("effectiveDate").GetString() ?? "", e.GetProperty("rate").GetDecimal())).ToList();
        return ApiCallResult<IReadOnlyList<FinExchangeRateDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> UpsertFinanceExchangeRateAsync(string fromCurrency, string toCurrency, int rateType, DateOnly effectiveDate, decimal rate, CancellationToken ct = default)
        => FinSendAsync(HttpMethod.Post, "/api/v1/finance/exchange-rates", new
        {
            fromCurrency, toCurrency, rateType, effectiveDate = effectiveDate.ToString("yyyy-MM-dd"), rate
        }, ct);

    public async Task<ApiCallResult<FinCashFlowSummaryDto>> GetFinanceCashFlowAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, $"/api/v1/finance/reports/cash-flow?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var e = res.Value;
        return ApiCallResult<FinCashFlowSummaryDto>.Ok(new FinCashFlowSummaryDto(
            e.GetProperty("operatingCashFlow").GetDecimal(),
            e.GetProperty("investingCashFlow").GetDecimal(),
            e.GetProperty("financingCashFlow").GetDecimal(),
            e.GetProperty("netCashChange").GetDecimal(),
            e.GetProperty("endingCashBalance").GetDecimal()));
    }

    public async Task<ApiCallResult<IReadOnlyList<FinBankStatementDto>>> ListFinanceBankStatementsAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, $"/api/v1/finance/bank-statements?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new FinBankStatementDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("statementNo").GetString() ?? "",
            e.GetProperty("periodStart").GetString() ?? "", e.GetProperty("periodEnd").GetString() ?? "",
            e.GetProperty("openingBalance").GetDecimal(), e.GetProperty("closingBalance").GetDecimal(),
            e.GetProperty("status").ToString())).ToList();
        return ApiCallResult<IReadOnlyList<FinBankStatementDto>>.Ok(list);
    }

    public async Task<ApiCallResult<IReadOnlyList<FinPettyCashDto>>> ListFinancePettyCashAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, $"/api/v1/finance/petty-cash?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new FinPettyCashDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("voucherNo").GetString() ?? "",
            e.GetProperty("voucherDate").GetString() ?? "", e.GetProperty("amount").GetDecimal(),
            e.GetProperty("description").GetString() ?? "", e.GetProperty("status").ToString(),
            e.GetProperty("requestedBy").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<FinPettyCashDto>>.Ok(list);
    }

    public async Task<ApiCallResult<IReadOnlyList<FinFixedAssetDto>>> ListFinanceFixedAssetsAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, $"/api/v1/finance/fixed-assets?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new FinFixedAssetDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("assetCode").GetString() ?? "",
            e.GetProperty("name").GetString() ?? "", e.GetProperty("acquisitionDate").GetString() ?? "",
            e.GetProperty("acquisitionCost").GetDecimal(), e.GetProperty("accumulatedDepreciation").GetDecimal(),
            e.GetProperty("netBookValue").GetDecimal(), e.GetProperty("status").ToString())).ToList();
        return ApiCallResult<IReadOnlyList<FinFixedAssetDto>>.Ok(list);
    }

    public Task<ApiCallResult<JsonElement>> RunFinanceMonthlyDepreciationAsync(Guid legalEntityId, Guid fiscalPeriodId, CancellationToken ct = default)
        => FinSendAsync(HttpMethod.Post, "/api/v1/finance/fixed-assets/depreciate", new { legalEntityId, fiscalPeriodId }, ct);

    public async Task<ApiCallResult<IReadOnlyList<FinBudgetDto>>> ListFinanceBudgetsAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, $"/api/v1/finance/budgets?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new FinBudgetDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("fiscalYear").GetInt32(),
            e.GetProperty("code").GetString() ?? "", e.GetProperty("name").GetString() ?? "",
            e.GetProperty("status").ToString())).ToList();
        return ApiCallResult<IReadOnlyList<FinBudgetDto>>.Ok(list);
    }

    public async Task<ApiCallResult<IReadOnlyList<FinClosingChecklistDto>>> ListFinancePeriodClosingsAsync(Guid legalEntityId, CancellationToken ct = default)
    {
        var res = await FinSendAsync(HttpMethod.Get, $"/api/v1/finance/period-closing?legalEntityId={legalEntityId}", null, ct);
        if (!res.IsSuccess) return new(false, null, res.Problem);
        var list = res.Value.EnumerateArray().Select(e => new FinClosingChecklistDto(
            e.GetProperty("id").GetGuid(), e.GetProperty("fiscalPeriodId").GetGuid(),
            e.GetProperty("subledgerReconciled").GetBoolean(), e.GetProperty("bankReconciled").GetBoolean(),
            e.GetProperty("depreciationPosted").GetBoolean(), e.GetProperty("fxRevalued").GetBoolean(),
            e.GetProperty("financialStatementSha256").GetString() ?? "", e.GetProperty("closedBy").GetString() ?? "")).ToList();
        return ApiCallResult<IReadOnlyList<FinClosingChecklistDto>>.Ok(list);
    }
}

public sealed record FinExchangeRateDto(Guid Id, string FromCurrency, string ToCurrency, string RateType, string EffectiveDate, decimal Rate);
public sealed record FinCashFlowSummaryDto(decimal OperatingCashFlow, decimal InvestingCashFlow, decimal FinancingCashFlow, decimal NetCashChange, decimal EndingCashBalance);
public sealed record FinBankStatementDto(Guid Id, string StatementNo, string PeriodStart, string PeriodEnd, decimal OpeningBalance, decimal ClosingBalance, string Status);
public sealed record FinPettyCashDto(Guid Id, string VoucherNo, string VoucherDate, decimal Amount, string Description, string Status, string RequestedBy);
public sealed record FinFixedAssetDto(Guid Id, string AssetCode, string Name, string AcquisitionDate, decimal AcquisitionCost, decimal AccumulatedDepreciation, decimal NetBookValue, string Status);
public sealed record FinBudgetDto(Guid Id, int FiscalYear, string Code, string Name, string Status);
public sealed record FinClosingChecklistDto(Guid Id, Guid FiscalPeriodId, bool SubledgerReconciled, bool BankReconciled, bool DepreciationPosted, bool FxRevalued, string FinancialStatementSha256, string ClosedBy);
