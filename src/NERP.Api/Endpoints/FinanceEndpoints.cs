using NERP.Api.Middleware;
using NERP.Modules.Finance.Application;
using NERP.Modules.Finance.Domain;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record CreateAccountRequest(Guid LegalEntityId, string Code, string Name, AccountType AccountType, Guid? ParentAccountId = null, bool IsPostable = true);
public sealed record CreateCostCenterRequest(Guid LegalEntityId, string Code, string Name);
public sealed record CreateFiscalPeriodRequest(Guid LegalEntityId, string Code, DateTimeOffset StartDateUtc, DateTimeOffset EndDateUtc);
public sealed record ReopenPeriodRequest(string Reason);
public sealed record PostJournalRequest(Guid LegalEntityId, DateTimeOffset PostingDateUtc, string CurrencyCode, string Description, string SourceDocType, string SourceDocId, IReadOnlyList<JournalLineInput> Lines, string? IdempotencyKey = null);
public sealed record ReverseJournalRequest(DateTimeOffset ReversalDateUtc, string Reason, string? IdempotencyKey = null);
public sealed record CreateCashBankRequest(Guid LegalEntityId, Guid GlAccountId, string Code, string Name, string CurrencyCode = "IDR");
public sealed record RecordArInvoiceRequest(Guid LegalEntityId, Guid CustomerId, Guid ArControlAccountId, Guid RevenueAccountId, string SourceDocNo, decimal TotalAmount, string CurrencyCode, DateTimeOffset PostingDateUtc, string? IdempotencyKey = null);
public sealed record RecordApBillRequest(Guid LegalEntityId, Guid SupplierId, Guid ApControlAccountId, Guid ExpenseOrClearingAccountId, string SourceDocNo, decimal TotalAmount, string CurrencyCode, DateTimeOffset PostingDateUtc, string? IdempotencyKey = null);
public sealed record PostSettlementRequest(Guid SubledgerDocumentId, Guid CashBankAccountId, decimal Amount, DateTimeOffset PostingDateUtc, string? IdempotencyKey = null, bool AllowOverdraft = false);

public static class FinanceEndpoints
{
    public static void MapPhase7FinanceEndpoints(this RouteGroupBuilder v1)
    {
        var fin = v1.MapGroup("/finance");

        fin.MapGet("/accounts", async (HttpContext http, Guid legalEntityId, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.ListAccountsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/accounts", async (HttpContext http, CreateAccountRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, req.LegalEntityId, async p =>
            {
                var res = await service.CreateAccountAsync(p.TenantId, req.LegalEntityId, req.Code, req.Name, req.AccountType, req.ParentAccountId, req.IsPostable, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.account.created", "Account", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/accounts/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/cost-centers", async (HttpContext http, Guid legalEntityId, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.ListCostCentersAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/cost-centers", async (HttpContext http, CreateCostCenterRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, req.LegalEntityId, async p =>
            {
                var res = await service.CreateCostCenterAsync(p.TenantId, req.LegalEntityId, req.Code, req.Name, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.cost_center.created", "CostCenter", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/cost-centers/{res.Value.Id}", res.Value);
            }));

        fin.MapGet("/periods", async (HttpContext http, Guid legalEntityId, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.ListPeriodsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/periods", async (HttpContext http, CreateFiscalPeriodRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinancePeriodManage, req.LegalEntityId, async p =>
            {
                var res = await service.CreateFiscalPeriodAsync(p.TenantId, req.LegalEntityId, req.Code, req.StartDateUtc, req.EndDateUtc, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.period.created", "FiscalPeriod", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/periods/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/periods/{periodId:guid}/close", async (HttpContext http, Guid periodId, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinancePeriodManage, null, async p =>
            {
                var before = await service.GetPeriodByIdAsync(p.TenantId, periodId, ct);
                var res = await service.ClosePeriodAsync(p.TenantId, periodId, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.period.closed", "FiscalPeriod", res.Value!.Id.ToString(), res.Value, null, ct, beforePayload: before);
                return Results.Ok(res.Value);
            }));

        fin.MapPost("/periods/{periodId:guid}/reopen", async (HttpContext http, Guid periodId, ReopenPeriodRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinancePeriodReopen, null, async p =>
            {
                var before = await service.GetPeriodByIdAsync(p.TenantId, periodId, ct);
                var res = await service.ReopenPeriodAsync(p.TenantId, periodId, req.Reason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.period.reopened", "FiscalPeriod", res.Value!.Id.ToString(), res.Value, req.Reason, ct, beforePayload: before);
                return Results.Ok(res.Value);
            }));

        fin.MapPost("/periods/{periodId:guid}/lock", async (HttpContext http, Guid periodId, ReopenPeriodRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinancePeriodManage, null, async p =>
            {
                var before = await service.GetPeriodByIdAsync(p.TenantId, periodId, ct);
                var res = await service.LockPeriodAsync(p.TenantId, periodId, req.Reason, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.period.locked", "FiscalPeriod", res.Value!.Id.ToString(), res.Value, req.Reason, ct, beforePayload: before);
                return Results.Ok(res.Value);
            }));

        fin.MapGet("/journals", async (HttpContext http, Guid legalEntityId, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.ListJournalsAsync(p.TenantId, legalEntityId, ct))));

        fin.MapPost("/journals", async (HttpContext http, PostJournalRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalPost, req.LegalEntityId, async p =>
            {
                var idem = ResolveIdem(http, req.IdempotencyKey);
                var res = await service.PostJournalAsync(p.TenantId, req.LegalEntityId, req.PostingDateUtc, req.CurrencyCode, req.Description, req.SourceDocType, req.SourceDocId, req.Lines, idem, http.TraceIdentifier, p.Username, null, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.journal.posted", "JournalEntry", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/journals/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/journals/{journalId:guid}/reverse", async (HttpContext http, Guid journalId, ReverseJournalRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceJournalReverse, null, async p =>
            {
                var idem = ResolveIdem(http, req.IdempotencyKey);
                var res = await service.ReverseJournalAsync(p.TenantId, journalId, req.ReversalDateUtc, req.Reason, idem, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.journal.reversed", "JournalEntry", res.Value!.Id.ToString(), res.Value, req.Reason, ct);
                return Results.Created($"/api/v1/finance/journals/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/cash-bank", async (HttpContext http, CreateCashBankRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceCoaWrite, req.LegalEntityId, async p =>
            {
                var res = await service.CreateCashBankAccountAsync(p.TenantId, req.LegalEntityId, req.GlAccountId, req.Code, req.Name, req.CurrencyCode, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.cash_bank.created", "CashBankAccount", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/cash-bank/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/ar/invoices", async (HttpContext http, RecordArInvoiceRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceArPost, req.LegalEntityId, async p =>
            {
                var idem = ResolveIdem(http, req.IdempotencyKey);
                var res = await service.RecordArInvoiceAsync(p.TenantId, req.LegalEntityId, req.CustomerId, req.ArControlAccountId, req.RevenueAccountId, req.SourceDocNo, req.TotalAmount, req.CurrencyCode, req.PostingDateUtc, idem, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.ar.invoice_recorded", "SubledgerDocument", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/ar/invoices/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/ap/bills", async (HttpContext http, RecordApBillRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceApPost, req.LegalEntityId, async p =>
            {
                var idem = ResolveIdem(http, req.IdempotencyKey);
                var res = await service.RecordApBillAsync(p.TenantId, req.LegalEntityId, req.SupplierId, req.ApControlAccountId, req.ExpenseOrClearingAccountId, req.SourceDocNo, req.TotalAmount, req.CurrencyCode, req.PostingDateUtc, idem, http.TraceIdentifier, p.Username, ct);
                if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
                await AuditAsync(http, p, platform, "finance.ap.bill_recorded", "SubledgerDocument", res.Value!.Id.ToString(), res.Value, null, ct);
                return Results.Created($"/api/v1/finance/ap/bills/{res.Value.Id}", res.Value);
            }));

        fin.MapPost("/settlements", async (HttpContext http, PostSettlementRequest req, FinanceService service, PlatformService platform, CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            var doc = await service.GetSubledgerDocumentAsync(principal.TenantId, req.SubledgerDocumentId, ct);
            if (doc is null)
            {
                return Problem(http, StatusCodes.Status404NotFound, "FIN_SUBLEDGER_NOT_FOUND", "Subledger document not found in tenant scope.");
            }

            var requiredPermission = doc.Kind == SubledgerKind.ApBill
                ? PermissionCodes.FinanceApPost
                : PermissionCodes.FinanceArPost;

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, requiredPermission, principal.TenantId, doc.LegalEntityId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{requiredPermission}' permission or LegalEntity scope.");
            }

            var idem = ResolveIdem(http, req.IdempotencyKey);
            var res = await service.PostSettlementAsync(principal.TenantId, req.SubledgerDocumentId, req.CashBankAccountId, req.Amount, req.PostingDateUtc, idem, http.TraceIdentifier, principal.Username, ct, req.AllowOverdraft);
            if (!res.IsSuccess) return MapError(http, res.Error!.Code, res.Error.Message);
            await AuditAsync(http, principal, platform, "finance.subledger.settled", "SubledgerSettlement", res.Value!.Id.ToString(), res.Value, null, ct);
            return Results.Created($"/api/v1/finance/settlements/{res.Value.Id}", res.Value);
        });

        fin.MapGet("/reconcile-subledger", async (HttpContext http, Guid legalEntityId, SubledgerKind kind, Guid controlAccountId, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.ReconcileSubledgerAsync(p.TenantId, legalEntityId, kind, controlAccountId, ct))));

        fin.MapGet("/reports/trial-balance", async (HttpContext http, Guid legalEntityId, DateTimeOffset? asOfUtc, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.GetTrialBalanceAsync(p.TenantId, legalEntityId, asOfUtc ?? DateTimeOffset.UtcNow, ct))));

        fin.MapGet("/reports/profit-and-loss", async (HttpContext http, Guid legalEntityId, DateTimeOffset fromUtc, DateTimeOffset toUtc, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.GetProfitAndLossAsync(p.TenantId, legalEntityId, fromUtc, toUtc, ct))));

        fin.MapGet("/reports/balance-sheet", async (HttpContext http, Guid legalEntityId, DateTimeOffset? asOfUtc, FinanceService service, CancellationToken ct) =>
            await WithAuthAsync(http, PermissionCodes.FinanceRead, legalEntityId, async p =>
                Results.Ok(await service.GetBalanceSheetAsync(p.TenantId, legalEntityId, asOfUtc ?? DateTimeOffset.UtcNow, ct))));
    }

    private static string ResolveIdem(HttpContext http, string? bodyKey) =>
        !string.IsNullOrWhiteSpace(bodyKey) ? bodyKey.Trim() : http.Request.Headers["Idempotency-Key"].ToString().Trim();

    private static async Task<IResult> WithAuthAsync(HttpContext http, string permission, Guid? legalEntityId, Func<AuthenticatedPrincipal, Task<IResult>> action)
    {
        var principal = http.GetNerpPrincipal();
        if (principal is null) return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");

        if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, permission, principal.TenantId, legalEntityId))
        {
            return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", $"Missing '{permission}' permission or legal entity scope.");
        }

        return await action(principal);
    }

    private static Task AuditAsync<T>(HttpContext http, AuthenticatedPrincipal p, PlatformService platform, string action, string entityType, string entityId, T payload, string? reason, CancellationToken ct, object? beforePayload = null) =>
        platform.RecordAuditAsync(
            new AuditContext(p.TenantId, p.UserId, p.DeviceId.ToString(), http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString()),
            action,
            entityType,
            entityId,
            beforePayload is null ? null : System.Text.Json.JsonSerializer.Serialize(beforePayload),
            System.Text.Json.JsonSerializer.Serialize(payload),
            reason,
            ct);

    private static IResult MapError(HttpContext http, string code, string detail)
    {
        var status = code is "FIN_PERIOD_CLOSED"
            or "FIN_PERIOD_LOCKED"
            or "FIN_PERIOD_MUST_BE_CLOSED"
            or "FIN_PERIOD_OVERLAP"
            or "FIN_DUPLICATE_PERIOD"
            or "FIN_OVER_ALLOCATION"
            or "FIN_CASH_OVERDRAFT"
            or "FIN_DUPLICATE_ACCOUNT"
            or "FIN_ALREADY_REVERSED"
            or "FIN_CANNOT_REVERSE_REVERSAL"
            or "FIN_CURRENCY_MISMATCH"
            ? StatusCodes.Status409Conflict
            : code.Contains("NOT_FOUND", StringComparison.Ordinal)
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;
        return Problem(http, status, code, detail);
    }

    private static IResult Problem(HttpContext http, int statusCode, string code, string detail) =>
        Results.Json(new
        {
            type = $"https://nerp.internal/errors/{code.ToLowerInvariant()}",
            title = code,
            status = statusCode,
            detail,
            correlationId = http.TraceIdentifier
        }, statusCode: statusCode, contentType: "application/problem+json");
}
