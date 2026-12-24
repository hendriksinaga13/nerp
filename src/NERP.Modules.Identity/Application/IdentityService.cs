using NERP.Domain.Shared;
using NERP.Modules.Identity.Domain;

namespace NERP.Modules.Identity.Application;

public interface IIdentityRepository
{
    Task<UserRecord?> GetUserByUsernameAsync(Guid tenantId, string username, CancellationToken cancellationToken = default);
    Task<UserRecord?> GetUserByIdAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserRecord>> ListUsersAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task SaveUserAsync(UserRecord user, CancellationToken cancellationToken = default);

    Task<RoleRecord?> GetRoleByCodeAsync(Guid tenantId, string code, CancellationToken cancellationToken = default);
    Task<RoleRecord?> GetRoleByIdAsync(Guid tenantId, Guid roleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, RoleRecord>> GetRolesByIdsAsync(Guid tenantId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default);
    Task SaveRoleAsync(RoleRecord role, CancellationToken cancellationToken = default);

    Task AddScopeAssignmentAsync(UserScopeAssignment assignment, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UserScopeAssignment>> ListUserAssignmentsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default);

    Task<DeviceSessionRecord?> GetDeviceByKeyAsync(Guid tenantId, Guid userId, string deviceKey, CancellationToken cancellationToken = default);
    Task<DeviceSessionRecord?> GetDeviceByIdAsync(Guid tenantId, Guid deviceId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DeviceSessionRecord>> ListDevicesAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task SaveDeviceAsync(DeviceSessionRecord device, CancellationToken cancellationToken = default);

    Task AddRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default);
    Task<RefreshTokenRecord?> GetRefreshTokenByHashAsync(string tokenHash, Guid? tenantId = null, CancellationToken cancellationToken = default);
    Task<bool> TryMarkRefreshTokenUsedAsync(Guid tenantId, Guid tokenId, DateTimeOffset usedAtUtc, CancellationToken cancellationToken = default);
    Task UpdateRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default);
    Task RevokeTokenFamilyAsync(Guid tenantId, Guid familyId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default);
    Task RevokeDeviceTokensAsync(Guid tenantId, Guid deviceId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default);
    Task RevokeUserTokensAsync(Guid tenantId, Guid userId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default);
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
    // Fixed-size striped lock pool prevents concurrent DeviceSessionRecord duplicate races with zero memory leak.
    private static readonly SemaphoreSlim[] DeviceUpsertLocks =
        Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private readonly Lazy<string> _dummyPasswordHash =
        new(() => passwordHasher.HashPassword("NerpDummyTimingDefense!2026#Const"));

    public async Task<Result<UserRecord>> BootstrapTenantAdminAsync(
        Guid tenantId,
        string username,
        string email,
        string initialPassword,
        string createdBy,
        CancellationToken cancellationToken = default,
        bool mustChangePassword = true)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<UserRecord>.Failure("IAM_INVALID_TENANT", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email))
        {
            return Result<UserRecord>.Failure("IAM_INVALID_USER", "Username and email are required.");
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
            MustChangePassword: mustChangePassword,
            IsActive: true,
            Version: 0,
            CreatedAtUtc: clock.UtcNow,
            CreatedBy: string.IsNullOrWhiteSpace(createdBy) ? "system" : createdBy.Trim());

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
        CancellationToken cancellationToken = default,
        AuthenticatedPrincipal? creator = null)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<UserRecord>.Failure("IAM_INVALID_TENANT", "Tenant ID is required.");
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(roleCode))
        {
            return Result<UserRecord>.Failure("IAM_INVALID_USER", "Username, email, and roleCode are required.");
        }

        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
        {
            return Result<UserRecord>.Failure("IAM_WEAK_PASSWORD", "Password must be at least 12 characters.");
        }

        var normalizedUser = username.Trim().ToLowerInvariant();
        var duplicateUser = await repository.GetUserByUsernameAsync(tenantId, normalizedUser, cancellationToken);
        if (duplicateUser is not null)
        {
            return Result<UserRecord>.Failure("IAM_DUPLICATE_USERNAME", $"Username '{normalizedUser}' already exists in this tenant.");
        }

        var normalizedRoleCode = roleCode.Trim().ToUpperInvariant();
        var cleanPermissions = new HashSet<string>(
            (rolePermissions ?? new HashSet<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()),
            StringComparer.Ordinal);

        var role = await repository.GetRoleByCodeAsync(tenantId, normalizedRoleCode, cancellationToken);

        if (creator is not null)
        {
            var canWriteTargetScope = ScopedAuthorizationEvaluator.IsAuthorized(
                creator,
                PermissionCodes.IamUserWrite,
                tenantId,
                legalEntityId,
                branchId,
                warehouseId,
                requireWildcardForNullTarget: true);
            if (!canWriteTargetScope)
            {
                return Result<UserRecord>.Failure("IAM_SCOPE_ESCALATION_DENIED", "Caller scope cannot provision a user outside or broader than caller's own scope.");
            }

            var canAssignAnyRole = ScopedAuthorizationEvaluator.IsAuthorized(
                creator,
                PermissionCodes.IamRoleAssign,
                tenantId,
                legalEntityId,
                branchId,
                warehouseId,
                requireWildcardForNullTarget: true);

            if (role is not null && role.IsSystem && !canAssignAnyRole)
            {
                return Result<UserRecord>.Failure("IAM_SYSTEM_ROLE_DENIED", $"Assigning system role '{role.Code}' requires iam:role:assign covering the target scope.");
            }

            var effectivePerms = role is not null ? role.Permissions : cleanPermissions;
            if (!canAssignAnyRole && !ScopedAuthorizationEvaluator.CanDelegatePermissions(
                    creator, tenantId, effectivePerms, legalEntityId, branchId, warehouseId))
            {
                return Result<UserRecord>.Failure("IAM_PRIVILEGE_ESCALATION_DENIED", "Caller cannot grant permissions they do not hold in the target scope.");
            }
        }

        if (role is null)
        {
            role = new RoleRecord(
                Guid.NewGuid(),
                tenantId,
                normalizedRoleCode,
                roleCode.Trim(),
                false,
                cleanPermissions);
            await repository.SaveRoleAsync(role, cancellationToken);
        }

        var user = new UserRecord(
            Guid.NewGuid(),
            tenantId,
            normalizedUser,
            email.Trim().ToLowerInvariant(),
            passwordHasher.HashPassword(password),
            MustChangePassword: false,
            IsActive: true,
            Version: 0,
            CreatedAtUtc: clock.UtcNow,
            CreatedBy: string.IsNullOrWhiteSpace(createdBy) ? "system" : createdBy.Trim());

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
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_CREDENTIALS", "Invalid username or password.");
        }

        var user = await repository.GetUserByUsernameAsync(tenantId, username.Trim().ToLowerInvariant(), cancellationToken);
        if (user is null || !user.IsActive)
        {
            // Constant-time PBKDF2 dummy verification eliminates username-enumeration timing oracle (BUG-P2-05).
            _ = passwordHasher.VerifyPassword(password, _dummyPasswordHash.Value);
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_CREDENTIALS", "Invalid username or password.");
        }

        if (!passwordHasher.VerifyPassword(password, user.PasswordHash))
        {
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_CREDENTIALS", "Invalid username or password.");
        }

        var normalizedDeviceKey = string.IsNullOrWhiteSpace(deviceKey) ? "default-device" : deviceKey.Trim();
        var lockIdx = (int)((uint)HashCode.Combine(tenantId, user.Id, normalizedDeviceKey) % (uint)DeviceUpsertLocks.Length);
        var deviceLock = DeviceUpsertLocks[lockIdx];

        DeviceSessionRecord? device;
        await deviceLock.WaitAsync(cancellationToken);
        try
        {
            device = await repository.GetDeviceByKeyAsync(tenantId, user.Id, normalizedDeviceKey, cancellationToken);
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
        }
        finally
        {
            deviceLock.Release();
        }

        var principal = await BuildPrincipalAsync(user, device.Id, cancellationToken);
        return await IssueTokenPairAsync(principal, Guid.NewGuid(), cancellationToken);
    }

    public async Task<Result<AuthTokenResponse>> RefreshAsync(string rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return Result<AuthTokenResponse>.Failure("IAM_INVALID_REFRESH_TOKEN", "Refresh token is required.");
        }

        Guid? hintedTenantId = HmacJwtTokenService.TryExtractTenantIdFromRefreshToken(rawRefreshToken, out var parsedTid)
            ? parsedTid
            : null;

        var hash = jwtTokenService.HashToken(rawRefreshToken);
        var existing = await repository.GetRefreshTokenByHashAsync(hash, hintedTenantId, cancellationToken);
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
        if (device is null || device.IsRevoked || device.UserId != existing.UserId)
        {
            return Result<AuthTokenResponse>.Failure("IAM_DEVICE_REVOKED", "Device session has been revoked.");
        }

        var user = await repository.GetUserByIdAsync(existing.TenantId, existing.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Result<AuthTokenResponse>.Failure("IAM_USER_INACTIVE", "User account is inactive.");
        }

        // Atomic mark-used BEFORE minting replacement pair to prevent TOCTOU replay race (BUG-P0-05)
        var marked = await repository.TryMarkRefreshTokenUsedAsync(existing.TenantId, existing.Id, clock.UtcNow, cancellationToken);
        if (!marked)
        {
            await repository.RevokeTokenFamilyAsync(
                existing.TenantId,
                existing.TokenFamilyId,
                "Concurrent refresh token replay detected; entire token family revoked.",
                clock.UtcNow,
                cancellationToken);
            return Result<AuthTokenResponse>.Failure("IAM_REFRESH_REUSE_DETECTED", "Refresh token reuse detected. Session family has been revoked.");
        }

        var principal = await BuildPrincipalAsync(user, device.Id, cancellationToken);
        return await IssueTokenPairAsync(principal, existing.TokenFamilyId, cancellationToken);
    }

    public async Task<Result<bool>> ChangePasswordAsync(
        Guid tenantId,
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || userId == Guid.Empty)
        {
            return Result<bool>.Failure("IAM_INVALID_CREDENTIALS", "Tenant and user context are required.");
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 12)
        {
            return Result<bool>.Failure("IAM_WEAK_PASSWORD", "New password must be at least 12 characters.");
        }

        if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            return Result<bool>.Failure("IAM_PASSWORD_REUSE", "New password must differ from current password.");
        }

        var user = await repository.GetUserByIdAsync(tenantId, userId, cancellationToken);
        if (user is null || !user.IsActive || !passwordHasher.VerifyPassword(currentPassword, user.PasswordHash))
        {
            return Result<bool>.Failure("IAM_INVALID_CREDENTIALS", "Current password is invalid or user is inactive.");
        }

        var updated = user with
        {
            PasswordHash = passwordHasher.HashPassword(newPassword),
            MustChangePassword = false,
            Version = user.Version + 1
        };

        await repository.SaveUserAsync(updated, cancellationToken);
        await repository.RevokeUserTokensAsync(tenantId, userId, "Password changed; all active refresh tokens revoked.", clock.UtcNow, cancellationToken);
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

        if (device.IsRevoked)
        {
            await repository.RevokeDeviceTokensAsync(tenantId, deviceId, device.RevokedReason ?? "Revoked by administrator", clock.UtcNow, cancellationToken);
            return Result<DeviceSessionRecord>.Success(device);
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
        if (device is null || device.IsRevoked || device.UserId != payload.UserId)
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
        var grants = new List<ScopedRoleGrant>(assignments.Count);
        var roleIds = assignments.Select(a => a.RoleId).Distinct().ToList();
        var rolesById = roleIds.Count > 0
            ? await repository.GetRolesByIdsAsync(user.TenantId, roleIds, cancellationToken)
            : new Dictionary<Guid, RoleRecord>();

        foreach (var assignment in assignments)
        {
            if (rolesById.TryGetValue(assignment.RoleId, out var role))
            {
                var rolePermSet = new HashSet<string>(role.Permissions ?? new HashSet<string>(), StringComparer.Ordinal);
                foreach (var perm in rolePermSet)
                {
                    perms.Add(perm);
                }

                grants.Add(new ScopedRoleGrant(
                    role.Id,
                    rolePermSet,
                    assignment.TenantId,
                    assignment.LegalEntityId,
                    assignment.BranchId,
                    assignment.WarehouseId));
            }
        }

        return new AuthenticatedPrincipal(
            user.TenantId,
            user.Id,
            user.Username,
            deviceId,
            user.MustChangePassword,
            perms,
            assignments,
            grants);
    }

    private async Task<Result<AuthTokenResponse>> IssueTokenPairAsync(
        AuthenticatedPrincipal principal,
        Guid familyId,
        CancellationToken cancellationToken)
    {
        var accessToken = jwtTokenService.IssueAccessToken(principal, out var accessExp);
        var rawRefresh = $"t_{principal.TenantId:N}.{jwtTokenService.GenerateOpaqueRefreshToken()}";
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

    public Task<IReadOnlyList<UserRecord>> ListUsersAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        repository.ListUsersAsync(tenantId, cancellationToken);

    public Task<IReadOnlyList<DeviceSessionRecord>> ListDevicesAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        repository.ListDevicesAsync(tenantId, cancellationToken);
}
