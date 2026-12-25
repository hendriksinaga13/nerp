using NERP.Api.Middleware;
using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Domain;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record UpsertExchangeRateRequest(string FromCurrency, string ToCurrency, ExchangeRateType RateType, DateOnly EffectiveDate, decimal Rate);
public sealed record RunFxRevaluationRequest(Guid LegalEntityId, Guid FiscalPeriodId, string TargetCurrency, decimal BookedBaseRate, decimal ClosingRate, Guid FxGainLossAccountId, Guid TargetMonetaryGlAccountId);
public sealed record ImportBankStatementRequest(Guid LegalEntityId, Guid CashBankAccountId, string StatementNo, DateOnly PeriodStart, DateOnly PeriodEnd, decimal OpeningBalance, decimal ClosingBalance, IReadOnlyList<BankStatementLineInput> Lines);
public sealed record MatchBankStatementLineRequest(Guid JournalLineId);
public sealed record PostCashTransferRequest(Guid LegalEntityId, string TransferNo, Guid FromCashBankId, Guid ToCashBankId, decimal SourceAmount, decimal FxRate, DateTimeOffset PostingDateUtc, bool AllowOverdraft = false, string? IdempotencyKey = null);
public sealed record CreatePettyCashRequest(Guid LegalEntityId, Guid CashBankAccountId, Guid ExpenseAccountId, Guid? CostCenterId, string VoucherNo, DateOnly VoucherDate, decimal Amount, string Description);
public sealed record ApprovePettyCashRequest(bool AllowOverdraft = false);
public sealed record CreateAssetCategoryRequest(Guid LegalEntityId, string Code, string Name, DepreciationMethod DepreciationMethod, int UsefulLifeMonths, Guid AssetAccountId, Guid AccumDeprAccountId, Guid DeprExpenseAccountId);
public sealed record RegisterFixedAssetRequest(Guid LegalEntityId, Guid CategoryId, Guid? BranchId, Guid? CostCenterId, string AssetCode, string Name, DateOnly AcquisitionDate, decimal AcquisitionCost, decimal SalvageValue = 0m);
public sealed record RunDepreciationRequest(Guid LegalEntityId, Guid FiscalPeriodId);
public sealed record CreateBudgetRequest(Guid LegalEntityId, int FiscalYear, string Code, string Name);
public sealed record AddBudgetLineRequest(Guid AccountId, Guid FiscalPeriodId, Guid? CostCenterId, Guid? BranchId, decimal BudgetAmount);
public sealed record ExecutePeriodClosingRequest(Guid LegalEntityId, Guid FiscalPeriodId, bool IsYearEnd, Guid? RetainedEarningsAccountId, bool SubledgerReconciled = true, bool BankReconciled = true, bool DepreciationPosted = true, bool FxRevalued = true);

public static class FinanceEnterpriseEndpoints
{
    public static void MapFinanceEnterpriseEndpoints(this RouteGroupBuilder v1)
    {
        var fin = v1.MapGroup("/finance");

        // Wave FIN-1: Multi-Currency, FX Revaluation, AR/AP Aging & Cash Flow (PSAK 2 / PSAK 10)
        fin.MapGet("/exchange-rates", async (HttpContext http, string? fromCurrency, string? toCurrency, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, null, async p =>
                Results.Ok(await svc.ListExchangeRatesAsync(p.TenantId, fromCurrency, toCurrency, ct))));

        fin.MapPost("/exchange-rates", async (HttpContext http, UpsertExchangeRateRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, null, async p =>
            {
                var res = await svc.UpsertExchangeRateAsync(p.TenantId, req.FromCurrency, req.ToCurrency, req.RateType, req.EffectiveDate, req.Rate, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.exchange_rate.upserted", "ExchangeRate", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/exchange-rates/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/fx-revaluation", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListFxRevaluationsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/fx-revaluation", async (HttpContext http, RunFxRevaluationRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, req.LegalEntityId, async p =>
            {
                var res = await svc.RunFxRevaluationAsync(p.TenantId, req.LegalEntityId, req.FiscalPeriodId, req.TargetCurrency, req.BookedBaseRate, req.ClosingRate, req.FxGainLossAccountId, req.TargetMonetaryGlAccountId, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.fx_revaluation.executed", "FxRevaluationRun", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/fx-revaluation/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/aging", async (HttpContext http, Guid legalEntityId, SubledgerKind kind, DateOnly? asOfDate, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.GetSubledgerAgingAsync(p.TenantId, legalEntityId, kind, asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow), ct))));

        fin.MapGet("/reports/cash-flow", async (HttpContext http, Guid legalEntityId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.GetCashFlowStatementAsync(p.TenantId, legalEntityId, fromUtc ?? DateTimeOffset.UtcNow.AddMonths(-1), toUtc ?? DateTimeOffset.UtcNow, ct))));

        // Wave FIN-2: Treasury — Bank Statements, Reconciliation, Cash Transfers & Petty Cash SoD
        fin.MapGet("/cash-banks", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListCashBankAccountsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapGet("/bank-statements", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListBankStatementsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/bank-statements", async (HttpContext http, ImportBankStatementRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, req.LegalEntityId, async p =>
            {
                var res = await svc.ImportBankStatementAsync(p.TenantId, req.LegalEntityId, req.CashBankAccountId, req.StatementNo, req.PeriodStart, req.PeriodEnd, req.OpeningBalance, req.ClosingBalance, req.Lines, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.bank_statement.imported", "BankStatement", res.Value.Statement.Id.ToString(), res.Value.Statement, ct);
                return Results.Created($"/api/v1/finance/bank-statements/{res.Value.Statement.Id}", new { statement = res.Value.Statement, lines = res.Value.Lines });
            }));

        fin.MapGet("/bank-statements/{statementId:guid}/lines", async (HttpContext http, Guid statementId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, null, async p =>
                Results.Ok(await svc.ListBankStatementLinesAsync(p.TenantId, statementId, ct))));

        fin.MapPost("/bank-statements/lines/{lineId:guid}/match", async (HttpContext http, Guid lineId, MatchBankStatementLineRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, null, async p =>
            {
                var res = await svc.MatchBankStatementLineAsync(p.TenantId, lineId, req.JournalLineId, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.bank_statement_line.matched", "BankStatementLine", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        fin.MapGet("/cash-transfers", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListCashTransfersAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/cash-transfers", async (HttpContext http, PostCashTransferRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, req.LegalEntityId, async p =>
            {
                var idem = req.IdempotencyKey ?? http.Request.Headers["Idempotency-Key"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
                var res = await svc.PostCashTransferAsync(p.TenantId, req.LegalEntityId, req.TransferNo, req.FromCashBankId, req.ToCashBankId, req.SourceAmount, req.FxRate, req.PostingDateUtc, req.AllowOverdraft, idem, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.cash_transfer.posted", "CashTransfer", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/cash-transfers/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/petty-cash", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListPettyCashVouchersAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/petty-cash", async (HttpContext http, CreatePettyCashRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, req.LegalEntityId, async p =>
            {
                var res = await svc.CreatePettyCashVoucherAsync(p.TenantId, req.LegalEntityId, req.CashBankAccountId, req.ExpenseAccountId, req.CostCenterId, req.VoucherNo, req.VoucherDate, req.Amount, req.Description, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.petty_cash.created", "PettyCashVoucher", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/petty-cash/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/petty-cash/{voucherId:guid}/approve", async (HttpContext http, Guid voucherId, ApprovePettyCashRequest? req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceApPost, null, async p =>
            {
                var res = await svc.ApproveAndPostPettyCashAsync(p.TenantId, voucherId, req?.AllowOverdraft ?? false, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.petty_cash.approved_and_posted", "PettyCashVoucher", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        // Wave FIN-3: Fixed Assets (PSAK 16), Depreciation, Budgeting & Period/Year-End Closing
        fin.MapGet("/asset-categories", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListAssetCategoriesAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/asset-categories", async (HttpContext http, CreateAssetCategoryRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, req.LegalEntityId, async p =>
            {
                var res = await svc.CreateAssetCategoryAsync(p.TenantId, req.LegalEntityId, req.Code, req.Name, req.DepreciationMethod, req.UsefulLifeMonths, req.AssetAccountId, req.AccumDeprAccountId, req.DeprExpenseAccountId, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.asset_category.created", "AssetCategory", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/asset-categories/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/fixed-assets", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListFixedAssetsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/fixed-assets", async (HttpContext http, RegisterFixedAssetRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, req.LegalEntityId, async p =>
            {
                var res = await svc.RegisterFixedAssetAsync(p.TenantId, req.LegalEntityId, req.CategoryId, req.BranchId, req.CostCenterId, req.AssetCode, req.Name, req.AcquisitionDate, req.AcquisitionCost, req.SalvageValue, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.fixed_asset.registered", "FixedAsset", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/fixed-assets/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/fixed-assets/depreciate", async (HttpContext http, RunDepreciationRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, req.LegalEntityId, async p =>
            {
                var res = await svc.RunMonthlyDepreciationAsync(p.TenantId, req.LegalEntityId, req.FiscalPeriodId, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.fixed_asset.depreciation_run", "AssetDepreciationSchedule", req.FiscalPeriodId.ToString(), new { count = res.Value!.Count }, ct);
                return Results.Ok(res.Value);
            }));

        fin.MapGet("/budgets", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListBudgetsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/budgets", async (HttpContext http, CreateBudgetRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, req.LegalEntityId, async p =>
            {
                var res = await svc.CreateBudgetAsync(p.TenantId, req.LegalEntityId, req.FiscalYear, req.Code, req.Name, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.budget.created", "Budget", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/budgets/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/budgets/{budgetId:guid}/approve", async (HttpContext http, Guid budgetId, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinancePeriodManage, null, async p =>
            {
                var res = await svc.ApproveBudgetAsync(p.TenantId, budgetId, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.budget.approved", "Budget", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Ok(res.Value);
            }));

        fin.MapPost("/budgets/{budgetId:guid}/lines", async (HttpContext http, Guid budgetId, AddBudgetLineRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, null, async p =>
            {
                var res = await svc.AddBudgetLineAsync(p.TenantId, budgetId, req.AccountId, req.FiscalPeriodId, req.CostCenterId, req.BranchId, req.BudgetAmount, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.budget_line.added", "BudgetLine", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/budgets/{budgetId}/lines/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/budgets/{budgetId:guid}/vs-actual", async (HttpContext http, Guid budgetId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, null, async p =>
            {
                var res = await svc.GetBudgetVsActualAsync(p.TenantId, budgetId, ct);
                return res.IsSuccess ? Results.Ok(res.Value) : MapError(http, res.Error!.Code, res.Error.Message);
            }));

        fin.MapGet("/period-closing", async (HttpContext http, Guid legalEntityId, FinanceEnterpriseService svc, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await svc.ListPeriodClosingChecklistsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/period-closing", async (HttpContext http, ExecutePeriodClosingRequest req, FinanceEnterpriseService svc, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinancePeriodManage, req.LegalEntityId, async p =>
            {
                var res = await svc.ExecutePeriodClosingAsync(p.TenantId, req.LegalEntityId, req.FiscalPeriodId, req.IsYearEnd, req.RetainedEarningsAccountId, req.SubledgerReconciled, req.BankReconciled, req.DepreciationPosted, req.FxRevalued, p.Username, http.TraceIdentifier, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.period_closing.executed", "PeriodClosingChecklist", res.Value!.Id.ToString(), res.Value, ct);
                return Results.Created($"/api/v1/finance/period-closing/{res.Value.Id}", res.Value);
            }));
    }

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Guid? legalEntityId, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null)
            return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId, legalEntityId))
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing permission '{permission}'.");
        return await action(principal);
    }

    private static IResult MapError(HttpContext http, string code, string message) => code switch
    {
        "NOT_FOUND" => Problem(http, StatusCodes.Status404NotFound, code, message),
        "FIN_SOD_VIOLATION" or "FORBIDDEN" => Problem(http, StatusCodes.Status403Forbidden, code, message),
        "CONFLICT" or "FIN_CASH_OVERDRAFT" or "FIN_BANK_LINE_ALREADY_MATCHED" or "FIN_PERIOD_CLOSED"
            => Problem(http, StatusCodes.Status409Conflict, code, message),
        _ => Problem(http, StatusCodes.Status400BadRequest, code, message)
    };

    private static IResult Problem(HttpContext http, int status, string code, string detail) =>
        Results.Json(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status,
            detail,
            correlationId = http.TraceIdentifier
        }, statusCode: status, contentType: "application/problem+json");

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, CancellationToken ct) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action, entityType, entityId, null, System.Text.Json.JsonSerializer.Serialize(payload), null, ct);
}
