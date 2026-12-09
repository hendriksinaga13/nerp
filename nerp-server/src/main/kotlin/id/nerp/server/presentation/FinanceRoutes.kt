package id.nerp.server.presentation

import id.nerp.server.application.AccountingService
import id.nerp.server.application.FinanceTreasuryReportService
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.RequestContext
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.api.ResponseMeta
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.CloseAccountingPeriodRequest
import id.nerp.shared.dto.CreateAccountingPeriodRequest
import id.nerp.shared.dto.CreateBankReconciliationRequest
import id.nerp.shared.dto.CreateCashBankAccountRequest
import id.nerp.shared.dto.CreateCashBankTxRequest
import id.nerp.shared.dto.CreateJournalEntryRequest
import id.nerp.shared.dto.CreateTaxInvoiceRequest
import id.nerp.shared.dto.ReverseJournalRequest
import id.nerp.shared.dto.UpdateAccountMappingRequest
import io.ktor.http.HttpStatusCode
import io.ktor.server.application.ApplicationCall
import io.ktor.server.auth.principal
import io.ktor.server.plugins.callid.callId
import io.ktor.server.plugins.origin
import io.ktor.server.request.header
import io.ktor.server.request.receive
import io.ktor.server.response.respond
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.post
import io.ktor.server.routing.put
import io.ktor.server.routing.route
import java.time.LocalDate

fun Route.financeRoutes(
    accountingService: AccountingService,
    treasuryReportService: FinanceTreasuryReportService,
) {
    route("/finance") {
        // =====================================================================
        // Accounting Periods & Period Closing
        // =====================================================================
        get("/periods") {
            call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            call.respond(ApiResponse.ok(accountingService.listPeriods(), ResponseMeta(requestId = call.callId)))
        }
        post("/periods") {
            val p = call.requireFinancePerm(Permission.FINANCE_PERIOD_CLOSE)
            val created = accountingService.createPeriod(call.receive<CreateAccountingPeriodRequest>(), call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/periods/{code}/close") {
            val p = call.requireFinancePerm(Permission.FINANCE_PERIOD_CLOSE)
            val code = call.parameters["code"] ?: ""
            val closed = accountingService.closePeriod(code, call.receive<CloseAccountingPeriodRequest>(), call.finCtx(p))
            call.respond(ApiResponse.ok(closed, ResponseMeta(requestId = call.callId)))
        }

        // =====================================================================
        // Auto-Journal Account Mappings
        // =====================================================================
        get("/account-mappings") {
            call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            call.respond(ApiResponse.ok(accountingService.listAccountMappings(), ResponseMeta(requestId = call.callId)))
        }
        put("/account-mappings/{key}") {
            val p = call.requireFinancePerm(Permission.MASTER_COA_MANAGE)
            val key = call.parameters["key"] ?: ""
            val updated = accountingService.updateAccountMapping(key, call.receive<UpdateAccountMappingRequest>(), call.finCtx(p))
            call.respond(ApiResponse.ok(updated, ResponseMeta(requestId = call.callId)))
        }

        // =====================================================================
        // General Journal & Reversal
        // =====================================================================
        get("/journals") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val data = accountingService.listJournals(
                principal = p,
                branchId = call.request.queryParameters["branchId"],
                dateFrom = call.request.queryParameters["dateFrom"],
                dateTo = call.request.queryParameters["dateTo"],
                sourceType = call.request.queryParameters["sourceType"],
            )
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        get("/journals/{id}") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val data = accountingService.getJournalById(p, call.parameters["id"] ?: "")
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/journals") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_POST)
            val created = accountingService.createManualJournal(call.receive<CreateJournalEntryRequest>(), call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        post("/journals/{id}/reverse") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_POST)
            val rev = accountingService.reverseJournal(call.parameters["id"] ?: "", call.receive<ReverseJournalRequest>(), call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(rev, ResponseMeta(requestId = call.callId)))
        }

        // =====================================================================
        // Cash & Bank Management + Reconciliation
        // =====================================================================
        get("/cash-accounts") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val data = treasuryReportService.listCashBankAccounts(p, call.request.queryParameters["branchId"])
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/cash-accounts") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_POST)
            val created = treasuryReportService.createCashBankAccount(call.receive<CreateCashBankAccountRequest>(), call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/cash-accounts/{id}/unreconciled-lines") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val lines = treasuryReportService.listUnreconciledBankLines(
                principal = p,
                cashBankAccountId = call.parameters["id"] ?: "",
                asOfDateStr = call.request.queryParameters["asOfDate"],
            )
            call.respond(ApiResponse.ok(lines, ResponseMeta(requestId = call.callId)))
        }
        get("/cash-transactions") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val data = treasuryReportService.listCashBankTransactions(p, call.request.queryParameters["branchId"])
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/cash-transactions") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_POST)
            val idemKey = call.request.header("Idempotency-Key")
            val created = treasuryReportService.createCashBankTransaction(call.receive<CreateCashBankTxRequest>(), idemKey, call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/reconciliations") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val data = treasuryReportService.listReconciliations(p, call.request.queryParameters["branchId"])
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/reconciliations") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_POST)
            val created = treasuryReportService.createBankReconciliation(call.receive<CreateBankReconciliationRequest>(), call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }

        // =====================================================================
        // Tax Management (PPN Masukan / Keluaran)
        // =====================================================================
        get("/tax/invoices") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val data = treasuryReportService.listTaxInvoices(
                principal = p,
                branchId = call.request.queryParameters["branchId"],
                taxType = call.request.queryParameters["taxType"],
                dateFrom = call.request.queryParameters["dateFrom"],
                dateTo = call.request.queryParameters["dateTo"],
            )
            call.respond(ApiResponse.ok(data, ResponseMeta(requestId = call.callId)))
        }
        post("/tax/invoices") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_POST)
            val created = treasuryReportService.createManualTaxInvoice(call.receive<CreateTaxInvoiceRequest>(), call.finCtx(p))
            call.respond(HttpStatusCode.Created, ApiResponse.ok(created, ResponseMeta(requestId = call.callId)))
        }
        get("/tax/summary") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfMonth(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val report = treasuryReportService.getTaxSummaryReport(p, call.request.queryParameters["branchId"], from, to)
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }

        // =====================================================================
        // Financial Statements (GL, Trial Balance, Balance Sheet, P&L, Cash Flow)
        // =====================================================================
        get("/reports/general-ledger") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val today = LocalDate.now()
            val coaId = call.request.queryParameters["coaId"] ?: ""
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfYear(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val report = treasuryReportService.getGeneralLedger(p, coaId, call.request.queryParameters["branchId"], from, to)
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }
        get("/reports/trial-balance") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfYear(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val report = treasuryReportService.getTrialBalance(p, call.request.queryParameters["branchId"], from, to)
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }
        get("/reports/balance-sheet") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val asOf = call.request.queryParameters["asOfDate"] ?: LocalDate.now().toString()
            val report = treasuryReportService.getBalanceSheet(p, call.request.queryParameters["branchId"], asOf)
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }
        get("/reports/profit-loss") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfYear(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val report = treasuryReportService.getProfitAndLoss(p, call.request.queryParameters["branchId"], from, to)
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }
        get("/reports/cash-flow") {
            val p = call.requireFinancePerm(Permission.FINANCE_JOURNAL_VIEW)
            val today = LocalDate.now()
            val from = call.request.queryParameters["dateFrom"] ?: today.withDayOfYear(1).toString()
            val to = call.request.queryParameters["dateTo"] ?: today.toString()
            val report = treasuryReportService.getCashFlowStatement(p, call.request.queryParameters["branchId"], from, to)
            call.respond(ApiResponse.ok(report, ResponseMeta(requestId = call.callId)))
        }
    }
}

private fun ApplicationCall.requireFinancePerm(permission: Permission): AuthPrincipal {
    val p = principal<NerpJwtPrincipal>()?.principal
        ?: throw ForbiddenException(message = "Konteks autentikasi tidak ditemukan.")
    if (!p.hasPermission(permission.code)) {
        throw ForbiddenException(message = "Izin '${permission.code}' diperlukan untuk tindakan ini.")
    }
    return p
}

private fun ApplicationCall.finCtx(principal: AuthPrincipal): RequestContext = RequestContext(
    principal = principal,
    ipAddress = request.origin.remoteAddress,
    requestId = callId ?: "unknown",
)
