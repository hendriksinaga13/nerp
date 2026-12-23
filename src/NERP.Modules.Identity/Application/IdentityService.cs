using NERP.Domain.Shared;
using NERP.Modules.Identity.Domain;

namespace NERP.Modules.Identity.Application;

public interface IIdentityRepository
{
    Task<UserRecord?> GetUserByUsernameAsync(Guid tenantId, string username, CancellationToken cancellationToken = default);
    Task<UserRecord?> GetUserByIdAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default);
    Task SaveUserAsync(UserRecord user, CancellationToken cancellationToken = default);

    Task<RoleRecord?> GetRoleByCodeAsync(Guid tenantId, string code, CancellationToken cancellationToken = default);
    Task<RoleRecord?> GetRoleByIdAsync(Guid tenantId, Guid roleId, CancellationToken cancellationToken = default);
    Task SaveRoleAsync(RoleRecord role, CancellationToken cancellationToken = default);

    Task AddScopeAssignmentAsync(UserScopeAssignment assignment, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserScopeAssignment>> ListUserAssignmentsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default);

    Task<DeviceSessionRecord?> GetDeviceByKeyAsync(Guid tenantId, Guid userId, string deviceKey, CancellationToken cancellationToken = default);
    Task<DeviceSessionRecord?> GetDeviceByIdAsync(Guid tenantId, Guid deviceId, CancellationToken cancellationToken = default);
    Task SaveDeviceAsync(DeviceSessionRecord device, CancellationToken cancellationToken = default);

    Task AddRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default);
    Task<RefreshTokenRecord?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task UpdateRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default);
    Task RevokeTokenFamilyAsync(Guid tenantId, Guid familyId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default);
    Task RevokeDeviceTokensAsync(Guid tenantId, Guid deviceId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default);
}

public sealed record AuthTokenResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    string RefreshToken,
    Guid TenantId,
    Guid UserId,
    Guid DeviceId,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions);

public sealed class IdentityService(
    IIdentityRepository repository,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    JwtOptions jwtOptions,
    IClock clock)
{
    public async Task<Result<UserRecord>> BootstrapTenantAdminAsync(
        Guid tenantId,
        string username,
        string email,
        string initialPassword,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<UserRecord>.Failure("IAM_INVALID_TENANT", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(initialPassword) || initialPassword.Length < 12)
        {
            return Result<UserRecord>.Failure("IAM_WEAK_PASSWORD", "Bootstrap password must be at least 12 characters.");
        }

        var adminRole = await repository.GetRoleByCodeAsync(tenantId, "TENANT_ADMIN", cancellationToken);
        if (adminRole is null)
        {
            adminRole = new RoleRecord(
                Guid.NewGuid(),
                tenantId,
                "TENANT_ADMIN",
                "Tenant Administrator",
                true,
                new HashSet<string>(PermissionCodes.TenantAdminDefaults, StringComparer.Ordinal));
            await repository.SaveRoleAsync(adminRole, cancellationToken);
        }

        var normalizedUser = username.Trim().ToLowerInvariant();
        var existing = await repository.GetUserByUsernameAsync(tenantId, normalizedUser, cancellationToken);
        if (existing is not null)
        {
            return Result<UserRecord>.Success(existing);
        }

        var user = new UserRecord(
            Guid.NewGuid(),
            tenantId,
            normalizedUser,
            email.Trim().ToLowerInvariant(),
            passwordHasher.HashPassword(initialPassword),
            MustChangePassword: true,
            IsActive: true,
            Version: 0,
            CreatedAtUtc: clock.UtcNow,
            CreatedBy: createdBy);

        await repository.SaveUserAsync(user, cancellationToken);
        await repository.AddScopeAssignmentAsync(
            new UserScopeAssignment(Guid.NewGuid(), tenantId, user.Id, adminRole.Id, null, null, null),
            cancellationToken);

        return Result<UserRecord>.Success(user);
    }

    public async Task<Result<UserRecord>> CreateUserWithScopedRoleAsync(
        Guid tenantId,
        string username,
        string email,
        string password,
        string roleCode,
        IReadOnlySet<string> rolePermissions,
        Guid? legalEntityId,
        Guid? branchId,
        Guid? warehouseId,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
        {
            return Result<UserRecord>.Failure("IAM_WEAK_PASSWORD", "Password must be at least 12 characters.");
        }

        var role = await repository.GetRoleByCodeAsync(tenantId, roleCode.Trim().ToUpperInvariant(), cancellationToken);
        if (role is null)
        {
            role = new RoleRecord(
                Guid.NewGuid(),
                tenantId,
                roleCode.Trim().ToUpperInvariant(),
                roleCode.Trim(),
                false,
                rolePermissions);
            await repository.SaveRoleAsync(role, cancellationToken);
        }

        var user = new UserRecord(
            Guid.NewGuid(),
            tenantId,
            username.Trim().ToLowerInvariant(),
            email.Trim().ToLowerInvariant(),
            passwordHasher.HashPassword(password),
            MustChangePassword: false,
            IsActive: true,
            Version: 0,
            CreatedAtUtc: clock.UtcNow,
            CreatedBy: createdBy);

        await repository.SaveUserAsync(user, cancellationToken);
        await repository.AddScopeAssignmentAsync(
            new UserScopeAssignment(Guid.NewGuid(), tenantId, user.Id, role.Id, legalEntityId, branchId, warehouseId),
            cancellationToken);

        return Result<UserRecord>.Success(user);
    }

    public async Task<Result<AuthTokenResponse>> LoginAsync(
        Guid tenantId,
        string username,
        string password,
        string deviceKey,
        string deviceName,
        string? fingerprint = null,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.GetUserByUsernameAsync(tenantId, username.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null || !user.IsActive || !passwordHasher.VerifyPassword(password, user.PasswordHash))
        {
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_CREDENTIALS", "Invalid username or password.");
        }

        var normalizedDeviceKey = string.IsNullOrWhiteSpace(deviceKey) ? "default-device" : deviceKey.Trim();
        var device = await repository.GetDeviceByKeyAsync(tenantId, user.Id, normalizedDeviceKey, cancellationToken);
        if (device is not null && device.IsRevoked)
        {
            return Result<AuthTokenResponse>.Failure("IAM_DEVICE_REVOKED", "This device has been revoked by an administrator.");
        }

        if (device is null)
        {
            device = new DeviceSessionRecord(
                Guid.NewGuid(),
                tenantId,
                user.Id,
                normalizedDeviceKey,
                string.IsNullOrWhiteSpace(deviceName) ? normalizedDeviceKey : deviceName.Trim(),
                fingerprint,
                false,
                null,
                null,
                clock.UtcNow,
                clock.UtcNow);
        }
        else
        {
            device = device with { LastSeenUtc = clock.UtcNow };
        }

        await repository.SaveDeviceAsync(device, cancellationToken);

        var principal = await BuildPrincipalAsync(user, device.Id, cancellationToken);
        return await IssueTokenPairAsync(principal, Guid.NewGuid(), cancellationToken);
    }

    public async Task<Result<AuthTokenResponse>> RefreshAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_REFRESH_TOKEN", "Refresh token is required.");
        }

        var hash = jwtTokenService.HashToken(rawRefreshToken);
        var existing = await repository.GetRefreshTokenByHashAsync(hash, cancellationToken);
        if (existing is null)
        {
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_REFRESH_TOKEN", "Refresh token is invalid.");
        }

        // Reuse detection: if an already-used or revoked token is presented, revoke the entire token family immediately!
        if (existing.UsedAtUtc.HasValue || existing.RevokedAtUtc.HasValue)
        {
            await repository.RevokeTokenFamilyAsync(
                existing.TenantId,
                existing.TokenFamilyId,
                "Refresh token reuse detected; entire token family revoked.",
                clock.UtcNow,
                cancellationToken);
            return Result<AuthTokenResponse>.Failure("IAM_REFRESH_REUSE_DETECTED", "Refresh token reuse detected. Session family has been revoked.");
        }

        if (existing.ExpiresAtUtc <= clock.UtcNow)
        {
            return Result<AuthTokenResponse>.Failure("IAM_REFRESH_EXPIRED", "Refresh token has expired.");
        }

        var device = await repository.GetDeviceByIdAsync(existing.TenantId, existing.DeviceId, cancellationToken);
        if (device is null || device.IsRevoked)
        {
            return Result<AuthTokenResponse>.Failure("IAM_DEVICE_REVOKED", "Device session has been revoked.");
        }

        var user = await repository.GetUserByIdAsync(existing.TenantId, existing.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Result<AuthTokenResponse>.Failure("IAM_USER_INACTIVE", "User account is inactive.");
        }

        var principal = await BuildPrincipalAsync(user, device.Id, cancellationToken);
        var newPair = await IssueTokenPairAsync(principal, existing.TokenFamilyId, cancellationToken);
        if (!newPair.IsSuccess || newPair.Value is null)
        {
            return newPair;
        }

        var newTokenHash = jwtTokenService.HashToken(newPair.Value.RefreshToken);
        var newRecord = await repository.GetRefreshTokenByHashAsync(newTokenHash, cancellationToken);
        await repository.UpdateRefreshTokenAsync(
            existing with { UsedAtUtc = clock.UtcNow, ReplacedByTokenId = newRecord?.Id },
            cancellationToken);

        return newPair;
    }

    public async Task<Result<bool>> ChangePasswordAsync(
        Guid tenantId,
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
        {
            return Result<bool>.Failure("IAM_WEAK_PASSWORD", "New password must be at least 12 characters.");
        }

        var user = await repository.GetUserByIdAsync(tenantId, userId, cancellationToken);
        if (user is null || !passwordHasher.VerifyPassword(currentPassword, user.PasswordHash))
        {
            return Result<bool>.Failure("IAM_INVALID_CREDENTIALS", "Current password is invalid.");
        }

        var updated = user with
        {
            PasswordHash = passwordHasher.HashPassword(newPassword),
            MustChangePassword = false,
            Version = user.Version + 1
        };

        await repository.SaveUserAsync(updated, cancellationToken);
        return Result<bool>.Success(true);
    }

    public async Task<Result<DeviceSessionRecord>> RevokeDeviceAsync(
        Guid tenantId,
        Guid deviceId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var device = await repository.GetDeviceByIdAsync(tenantId, deviceId, cancellationToken);
        if (device is null)
        {
            return Result<DeviceSessionRecord>.Failure("IAM_DEVICE_NOT_FOUND", "Device not found in tenant scope.");
        }

        var revoked = device with
        {
            IsRevoked = true,
            RevokedAtUtc = clock.UtcNow,
            RevokedReason = string.IsNullOrWhiteSpace(reason) ? "Revoked by administrator" : reason.Trim()
        };

        await repository.SaveDeviceAsync(revoked, cancellationToken);
        await repository.RevokeDeviceTokensAsync(tenantId, deviceId, revoked.RevokedReason!, clock.UtcNow, cancellationToken);
        return Result<DeviceSessionRecord>.Success(revoked);
    }

    public async Task<AuthenticatedPrincipal?> ResolvePrincipalAsync(JwtTokenPayload payload, CancellationToken cancellationToken = default)
    {
        var device = await repository.GetDeviceByIdAsync(payload.TenantId, payload.DeviceId, cancellationToken);
        if (device is null || device.IsRevoked)
        {
            return null;
        }

        var user = await repository.GetUserByIdAsync(payload.TenantId, payload.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        return await BuildPrincipalAsync(user, device.Id, cancellationToken);
    }

    private async Task<AuthenticatedPrincipal> BuildPrincipalAsync(UserRecord user, Guid deviceId, CancellationToken cancellationToken)
    {
        var assignments = await repository.ListUserAssignmentsAsync(user.TenantId, user.Id, cancellationToken);
        var perms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var assignment in assignments)
        {
            var role = await repository.GetRoleByIdAsync(user.TenantId, assignment.RoleId, cancellationToken);
            if (role is not null)
            {
                foreach (var perm in role.Permissions)
                {
                    perms.Add(perm);
                }
            }
        }

        return new AuthenticatedPrincipal(
            user.TenantId,
            user.Id,
            user.Username,
            deviceId,
            user.MustChangePassword,
            perms,
            assignments);
    }

    private async Task<Result<AuthTokenResponse>> IssueTokenPairAsync(
        AuthenticatedPrincipal principal,
        Guid familyId,
        CancellationToken cancellationToken)
    {
        var accessToken = jwtTokenService.IssueAccessToken(principal, out var accessExp);
        var rawRefresh = jwtTokenService.GenerateOpaqueRefreshToken();
        var refreshRecord = new RefreshTokenRecord(
            Guid.NewGuid(),
            principal.TenantId,
            principal.UserId,
            principal.DeviceId,
            familyId,
            jwtTokenService.HashToken(rawRefresh),
            clock.UtcNow.AddDays(jwtOptions.RefreshTokenDays),
            null,
            null,
            null,
            null,
            clock.UtcNow);

        await repository.AddRefreshTokenAsync(refreshRecord, cancellationToken);

        return Result<AuthTokenResponse>.Success(new AuthTokenResponse(
            accessToken,
            accessExp,
            rawRefresh,
            principal.TenantId,
            principal.UserId,
            principal.DeviceId,
            principal.MustChangePassword,
            principal.Permissions.OrderBy(p => p, StringComparer.Ordinal).ToArray()));
    }
}
