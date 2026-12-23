using NERP.Modules.Identity.Application;
using NERP.Modules.Platform.Application;

namespace NERP.Api.Endpoints;

public sealed record FirstRunBootstrapRequest(
    string CompanyCode,
    string CompanyName,
    string AdminUsername,
    string AdminEmail,
    string AdminPassword);

public sealed class FirstRunSetupGate
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _initializedCount;

    public bool IsInitialized => Volatile.Read(ref _initializedCount) > 0;
    public int TenantCount => Volatile.Read(ref _initializedCount);

    public void MarkInitialized() => Interlocked.Increment(ref _initializedCount);

    public async Task<T> RunExclusiveAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return await action();
        }
        finally
        {
            _lock.Release();
        }
    }
}

public static class FirstRunSetupEndpoints
{
    public static void MapFirstRunSetupEndpoints(this RouteGroupBuilder v1)
    {
        var setup = v1.MapGroup("/setup");

        setup.MapGet("/status", (FirstRunSetupGate gate) => Results.Ok(new
        {
            isInitialized = gate.IsInitialized,
            tenantCount = gate.TenantCount
        }));

        setup.MapPost("/bootstrap", async (
            HttpContext http,
            FirstRunBootstrapRequest req,
            FirstRunSetupGate gate,
            PlatformService platform,
            IdentityService identity,
            CancellationToken ct) =>
        {
            return await gate.RunExclusiveAsync(async () =>
            {
                if (gate.IsInitialized)
                {
                    return Problem(http, StatusCodes.Status409Conflict, "SETUP_ALREADY_COMPLETED",
                        "Initial setup has already been completed and is permanently locked.");
                }

                if (string.IsNullOrWhiteSpace(req.CompanyCode)
                    || string.IsNullOrWhiteSpace(req.CompanyName)
                    || string.IsNullOrWhiteSpace(req.AdminUsername)
                    || string.IsNullOrWhiteSpace(req.AdminEmail)
                    || string.IsNullOrWhiteSpace(req.AdminPassword)
                    || req.AdminPassword.Length < 8)
                {
                    return Problem(http, StatusCodes.Status400BadRequest, "SETUP_INVALID_INPUT",
                        "All fields are required and admin password must be at least 8 characters.");
                }

                var tenantResult = await platform.ProvisionTenantAsync(
                    req.CompanyCode.Trim(),
                    req.CompanyName.Trim(),
                    "first-run-wizard",
                    cancellationToken: ct);

                if (!tenantResult.IsSuccess || tenantResult.Value is null)
                {
                    return Problem(http, StatusCodes.Status400BadRequest, tenantResult.Error!.Code, tenantResult.Error.Message);
                }

                var adminResult = await identity.BootstrapTenantAdminAsync(
                    tenantResult.Value.Id,
                    req.AdminUsername.Trim(),
                    req.AdminEmail.Trim(),
                    req.AdminPassword,
                    "first-run-wizard",
                    ct);

                if (!adminResult.IsSuccess || adminResult.Value is null)
                {
                    return Problem(http, StatusCodes.Status400BadRequest, adminResult.Error!.Code, adminResult.Error.Message);
                }

                gate.MarkInitialized();

                var auditCtx = new AuditContext(tenantResult.Value.Id, adminResult.Value.Id, null, http.TraceIdentifier, http.Connection.RemoteIpAddress?.ToString());
                await platform.RecordAuditAsync(
                    auditCtx,
                    "platform.first_run_setup.completed",
                    "Tenant",
                    tenantResult.Value.Id.ToString(),
                    null,
                    AuditRedactor.RedactObject(new
                    {
                        tenantResult.Value.Id,
                        tenantResult.Value.Code,
                        tenantResult.Value.Name,
                        AdminUsername = adminResult.Value.Username,
                        AdminPassword = req.AdminPassword
                    }),
                    "Zero-code first-run GUI setup",
                    ct);

                return Results.Created($"/api/v1/platform/tenants/{tenantResult.Value.Id}", new
                {
                    isInitialized = true,
                    tenant = new { tenantResult.Value.Id, tenantResult.Value.Code, tenantResult.Value.Name },
                    admin = new { adminResult.Value.Id, adminResult.Value.Username, adminResult.Value.Email }
                });
            }, ct);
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
