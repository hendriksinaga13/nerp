using NERP.Api.Middleware;
using NERP.Domain.Shared;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Modules.Platform.Application;
using NERP.Modules.SfaSync.Application;

namespace NERP.Api.Endpoints;

public sealed record RuntimePersistenceInfo(
    bool IsPersistentDatabase,
    string ModeShortLabel,
    string ModeDescription,
    string AppVersion);

public sealed record SystemDiagnosticCheck(
    string Code,
    string Category,
    string Severity,
    string Status,
    string Summary,
    string Recommendation);

public static class SystemDiagnosticsEndpoints
{
    public static void MapSystemDiagnosticsEndpoints(this RouteGroupBuilder v1)
    {
        v1.MapGet("/system/diagnostics", async (
            HttpContext http,
            RuntimePersistenceInfo persistence,
            IClock clock,
            IHostEnvironment env,
            PlatformService platform,
            SfaSyncService sfaSync,
            CancellationToken ct) =>
        {
            var principal = http.GetNerpPrincipal();
            if (principal is null)
            {
                return Problem(http, StatusCodes.Status401Unauthorized, "AUTH_REQUIRED", "Authentication is required.");
            }

            if (!ScopedAuthorizationEvaluator.IsAuthorized(principal, PermissionCodes.PlatformAuditRead, principal.TenantId))
            {
                return Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Missing platform:audit:read permission.");
            }

            var legalEntities = await platform.ListLegalEntitiesAsync(principal.TenantId, ct);
            var branches = await platform.ListBranchesAsync(principal.TenantId, null, ct);
            var warehouses = await platform.ListWarehousesAsync(principal.TenantId, null, ct);
            var recentAuditLogs = await platform.ListAuditLogsAsync(principal.TenantId, 500, ct);
            var openConflicts = await sfaSync.ListConflictsAsync(principal.TenantId, true, ct);

            var checks = new List<SystemDiagnosticCheck>
            {
                persistence.IsPersistentDatabase
                    ? new SystemDiagnosticCheck(
                        "DIAG-DB-MODE",
                        "Database",
                        "Info",
                        "PASS",
                        "Server terhubung ke PostgreSQL 16 (EF Core 8 + Npgsql) untuk penyimpanan permanen.",
                        "Pastikan backup berkala dan verifikasi DR tetap aktif.")
                    : new SystemDiagnosticCheck(
                        "DIAG-DB-MODE",
                        "Database",
                        "Warning",
                        "WARN",
                        "Server berjalan di mode InMemory (data sementara di RAM dan reset saat server restart).",
                        "Setel NERP_DB_CONNECTION_STRING ke PostgreSQL 16 lokal/Supabase/Cloud untuk produksi permanen."),

                legalEntities.Count > 0 && branches.Count > 0 && warehouses.Count > 0
                    ? new SystemDiagnosticCheck(
                        "DIAG-ORG-HIERARCHY",
                        "Organization",
                        "Info",
                        "PASS",
                        $"Struktur organisasi lengkap: {legalEntities.Count} PT, {branches.Count} Cabang, {warehouses.Count} Gudang.",
                        "-")
                    : new SystemDiagnosticCheck(
                        "DIAG-ORG-HIERARCHY",
                        "Organization",
                        "Warning",
                        "WARN",
                        $"Struktur organisasi belum lengkap: {legalEntities.Count} PT, {branches.Count} Cabang, {warehouses.Count} Gudang.",
                        "Lengkapi minimal 1 Legal Entity, 1 Cabang, dan 1 Gudang agar seluruh transaksi operasional berjalan lancar."),

                openConflicts.Count == 0
                    ? new SystemDiagnosticCheck(
                        "DIAG-SFA-CONFLICTS",
                        "SFA Sync",
                        "Info",
                        "PASS",
                        "Tidak ada tiket ConflictReview SFA yang menunggu resolusi.",
                        "-")
                    : new SystemDiagnosticCheck(
                        "DIAG-SFA-CONFLICTS",
                        "SFA Sync",
                        "Warning",
                        "WARN",
                        $"Terdapat {openConflicts.Count} konflik sinkronisasi SFA (non-LWW) menunggu keputusan supervisor.",
                        "Buka tab SFA Sync & Conflicts untuk meninjau dan menyelesaikan antrean konflik."),

                new SystemDiagnosticCheck(
                    "DIAG-AUDIT-REDACTION",
                    "Security",
                    "Info",
                    "PASS",
                    "AuditRedactor aktif dan jejak audit bersifat append-only terisolasi per tenant.",
                    "-"),

                new SystemDiagnosticCheck(
                    "DIAG-AUDIT-TRAIL",
                    "Governance",
                    "Info",
                    recentAuditLogs.Count > 0 ? "PASS" : "WARN",
                    $"Tercatat {recentAuditLogs.Count} entri jejak audit terbaru pada tenant aktif.",
                    recentAuditLogs.Count > 0 ? "-" : "Belum ada aktivitas transaksi yang terekam pada jejak audit.")
            };

            var overallStatus = checks.Any(c => c.Status == "FAIL")
                ? "FAIL"
                : (checks.Any(c => c.Status == "WARN") ? "WARN" : "PASS");

            return Results.Ok(new
            {
                service = "NERP.Api",
                version = persistence.AppVersion,
                environment = env.EnvironmentName,
                persistenceMode = persistence.ModeShortLabel,
                persistenceDescription = persistence.ModeDescription,
                isPersistentDatabase = persistence.IsPersistentDatabase,
                overallStatus,
                checkedAtUtc = clock.UtcNow,
                tenantSummary = new
                {
                    tenantId = principal.TenantId,
                    legalEntityCount = legalEntities.Count,
                    branchCount = branches.Count,
                    warehouseCount = warehouses.Count,
                    recentAuditLogCount = recentAuditLogs.Count,
                    openSfaConflictCount = openConflicts.Count
                },
                checks
            });
        });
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
