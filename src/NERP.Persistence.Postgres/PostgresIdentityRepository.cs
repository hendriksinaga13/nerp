using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;

namespace NERP.Persistence.Postgres;

public sealed class PostgresIdentityRepository(PostgresDocumentStore store) : IIdentityRepository
{
    private const string Mod = "iam";

    public Task<UserRecord?> GetUserByUsernameAsync(Guid tenantId, string username, CancellationToken cancellationToken = default) =>
        store.GetByNaturalKeyAsync<UserRecord>(tenantId, Mod, "user", username.Trim().ToLowerInvariant(), cancellationToken);

    public Task<UserRecord?> GetUserByIdAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default) =>
        store.GetByIdAsync<UserRecord>(tenantId, Mod, "user", userId.ToString("D"), cancellationToken);

    public async Task<IReadOnlyList<UserRecord>> ListUsersAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        (await store.ListAsync<UserRecord>(tenantId, Mod, "user", cancellationToken)).OrderBy(u => u.Username).ToList();

    public Task SaveUserAsync(UserRecord user, CancellationToken cancellationToken = default) =>
        store.UpsertAsync(user.TenantId, Mod, "user", user.Id.ToString("D"), user, naturalKey: user.Username.Trim().ToLowerInvariant(), ct: cancellationToken);

    public Task<RoleRecord?> GetRoleByCodeAsync(Guid tenantId, string code, CancellationToken cancellationToken = default) =>
        store.GetByNaturalKeyAsync<RoleRecord>(tenantId, Mod, "role", code.Trim().ToUpperInvariant(), cancellationToken);

    public Task<RoleRecord?> GetRoleByIdAsync(Guid tenantId, Guid roleId, CancellationToken cancellationToken = default) =>
        store.GetByIdAsync<RoleRecord>(tenantId, Mod, "role", roleId.ToString("D"), cancellationToken);

    public Task SaveRoleAsync(RoleRecord role, CancellationToken cancellationToken = default) =>
        store.UpsertAsync(role.TenantId, Mod, "role", role.Id.ToString("D"), role, naturalKey: role.Code.Trim().ToUpperInvariant(), ct: cancellationToken);

    public Task AddScopeAssignmentAsync(UserScopeAssignment assignment, CancellationToken cancellationToken = default) =>
        store.UpsertAsync(assignment.TenantId, Mod, "scope_assignment", assignment.Id.ToString("D"), assignment, parentId: assignment.UserId.ToString("D"), ct: cancellationToken);

    public async Task<IReadOnlyList<UserScopeAssignment>> ListUserAssignmentsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default) =>
        await store.ListByParentAsync<UserScopeAssignment>(tenantId, Mod, "scope_assignment", userId.ToString("D"), cancellationToken);

    public Task<DeviceSessionRecord?> GetDeviceByKeyAsync(Guid tenantId, Guid userId, string deviceKey, CancellationToken cancellationToken = default) =>
        store.GetByNaturalKeyAsync<DeviceSessionRecord>(tenantId, Mod, "device", $"{userId:D}:{deviceKey}", cancellationToken);

    public Task<DeviceSessionRecord?> GetDeviceByIdAsync(Guid tenantId, Guid deviceId, CancellationToken cancellationToken = default) =>
        store.GetByIdAsync<DeviceSessionRecord>(tenantId, Mod, "device", deviceId.ToString("D"), cancellationToken);

    public async Task<IReadOnlyList<DeviceSessionRecord>> ListDevicesAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        (await store.ListAsync<DeviceSessionRecord>(tenantId, Mod, "device", cancellationToken)).OrderByDescending(d => d.LastSeenUtc).ToList();

    public Task SaveDeviceAsync(DeviceSessionRecord device, CancellationToken cancellationToken = default) =>
        store.UpsertAsync(device.TenantId, Mod, "device", device.Id.ToString("D"), device, naturalKey: $"{device.UserId:D}:{device.DeviceKey}", parentId: device.UserId.ToString("D"), ct: cancellationToken);

    public Task AddRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default) =>
        store.UpsertAsync(token.TenantId, Mod, "refresh_token", token.Id.ToString("D"), token, naturalKey: token.TokenHash, parentId: token.TokenFamilyId.ToString("D"), ct: cancellationToken);

    public Task<RefreshTokenRecord?> GetRefreshTokenByHashAsync(string tokenHash, Guid? tenantId = null, CancellationToken cancellationToken = default) =>
        tenantId.HasValue && tenantId.Value != Guid.Empty
            ? store.GetByNaturalKeyAsync<RefreshTokenRecord>(tenantId.Value, Mod, "refresh_token", tokenHash, cancellationToken)
            : store.GetGlobalByNaturalKeyAsync<RefreshTokenRecord>(Mod, "refresh_token", tokenHash, cancellationToken);

    public Task<bool> TryMarkRefreshTokenUsedAsync(Guid tenantId, Guid tokenId, DateTimeOffset usedAtUtc, CancellationToken cancellationToken = default) =>
        store.TryUpdateLockedAsync<RefreshTokenRecord>(
            tenantId,
            Mod,
            "refresh_token",
            tokenId.ToString("D"),
            current => current.UsedAtUtc.HasValue || current.RevokedAtUtc.HasValue ? null : current with { UsedAtUtc = usedAtUtc },
            cancellationToken);

    public Task UpdateRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default) =>
        store.UpsertAsync(token.TenantId, Mod, "refresh_token", token.Id.ToString("D"), token, naturalKey: token.TokenHash, parentId: token.TokenFamilyId.ToString("D"), ct: cancellationToken);

    public async Task RevokeTokenFamilyAsync(Guid tenantId, Guid familyId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        var tokens = await store.ListByParentAsync<RefreshTokenRecord>(tenantId, Mod, "refresh_token", familyId.ToString("D"), cancellationToken);
        foreach (var token in tokens)
        {
            if (!token.RevokedAtUtc.HasValue)
            {
                var updated = token with { RevokedAtUtc = revokedAtUtc, RevokedReason = reason };
                await UpdateRefreshTokenAsync(updated, cancellationToken);
            }
        }
    }

    public async Task RevokeDeviceTokensAsync(Guid tenantId, Guid deviceId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        var tokens = await store.ListAsync<RefreshTokenRecord>(tenantId, Mod, "refresh_token", cancellationToken);
        foreach (var token in tokens.Where(t => t.DeviceId == deviceId && !t.RevokedAtUtc.HasValue))
        {
            var updated = token with { RevokedAtUtc = revokedAtUtc, RevokedReason = reason };
            await UpdateRefreshTokenAsync(updated, cancellationToken);
        }
    }

    public async Task RevokeUserTokensAsync(Guid tenantId, Guid userId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        var tokens = await store.ListAsync<RefreshTokenRecord>(tenantId, Mod, "refresh_token", cancellationToken);
        foreach (var token in tokens.Where(t => t.UserId == userId && !t.RevokedAtUtc.HasValue))
        {
            var updated = token with { RevokedAtUtc = revokedAtUtc, RevokedReason = reason };
            await UpdateRefreshTokenAsync(updated, cancellationToken);
        }
    }
}
