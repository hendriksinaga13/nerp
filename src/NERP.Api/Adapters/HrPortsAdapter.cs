using NERP.Domain.Shared;
using NERP.Modules.Finance.Application;
using NERP.Modules.Hr.Application;
using NERP.Modules.Identity.Application;

namespace NERP.Api.Adapters;

/// <summary>
/// Composition-root adapter bridging NERP.Modules.Hr -> NERP.Modules.Finance (GL posting)
/// and NERP.Modules.Hr -> NERP.Modules.Identity (offboarding IAM token/device revocation)
/// while preserving strict ARCH-013 compile-time module isolation.
/// </summary>
public sealed class HrFinancePostingPortAdapter(FinanceService financeService) : IHrFinancePostingPort
{
    public async Task<Result<Guid>> PostBalancedPayrollJournalAsync(HrGlPostingRequest request, CancellationToken ct = default)
    {
        var accounts = await financeService.ListAccountsAsync(request.TenantId, request.LegalEntityId, ct);
        var byCode = accounts.ToDictionary(a => a.Code, StringComparer.OrdinalIgnoreCase);

        var lines = new List<JournalLineInput>(request.Lines.Count);
        foreach (var line in request.Lines)
        {
            if (!byCode.TryGetValue(line.AccountCode, out var account))
            {
                return Result<Guid>.Failure("FINANCE_ACCOUNT_NOT_FOUND", $"Finance COA account '{line.AccountCode}' not found for payroll GL posting.");
            }
            lines.Add(new JournalLineInput(account.Id, line.Debit, line.Credit, null, null, line.Description));
        }

        var postingUtc = new DateTimeOffset(request.PostingDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var res = await financeService.PostJournalAsync(
            request.TenantId,
            request.LegalEntityId,
            postingUtc,
            request.CurrencyCode,
            request.Description,
            "HR_PAYROLL",
            request.ReferenceNo,
            lines,
            request.IdempotencyKey,
            request.IdempotencyKey,
            request.PostedBy,
            null,
            ct);

        return res.IsSuccess
            ? Result<Guid>.Success(res.Value!.Id)
            : Result<Guid>.Failure(res.Error!.Code, res.Error.Message);
    }
}

public sealed class HrIdentityRevocationPortAdapter(
    IIdentityRepository identityRepository,
    IdentityService identityService,
    IClock clock) : IHrIdentityRevocationPort
{
    public async Task<Result<int>> RevokeAllUserAccessAsync(Guid tenantId, Guid userId, string reason, string revokedBy, CancellationToken ct = default)
    {
        var user = await identityRepository.GetUserByIdAsync(tenantId, userId, ct);
        if (user is null)
        {
            return Result<int>.Success(0);
        }

        var devices = await identityRepository.ListDevicesAsync(tenantId, ct);
        var revokedCount = 0;
        foreach (var device in devices.Where(d => d.UserId == userId && !d.IsRevoked))
        {
            var res = await identityService.RevokeDeviceAsync(tenantId, device.Id, $"{reason} (offboarded by {revokedBy})", ct);
            if (res.IsSuccess)
            {
                revokedCount++;
            }
        }

        await identityRepository.RevokeUserTokensAsync(
            tenantId,
            userId,
            $"{reason} (offboarded by {revokedBy})",
            clock.UtcNow,
            ct);

        if (user.IsActive)
        {
            await identityRepository.SaveUserAsync(user with { IsActive = false, Version = user.Version + 1 }, ct);
        }

        return Result<int>.Success(revokedCount);
    }
}
