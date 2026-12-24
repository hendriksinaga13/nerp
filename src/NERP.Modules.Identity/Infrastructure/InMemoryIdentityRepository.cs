using System.Collections.Concurrent;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;

namespace NERP.Modules.Identity.Infrastructure;

/// <summary>
/// Thread-safe fail-closed tenant-isolated Identity repository mirroring PostgreSQL RLS semantics.
/// </summary>
public sealed class InMemoryIdentityRepository : IIdentityRepository
{
    private readonly ConcurrentDictionary<Guid, UserRecord> _users = new();
    private readonly ConcurrentDictionary<Guid, RoleRecord> _roles = new();
    private readonly ConcurrentDictionary<Guid, UserScopeAssignment> _assignments = new();
    private readonly ConcurrentDictionary<Guid, DeviceSessionRecord> _devices = new();
    private readonly ConcurrentDictionary<Guid, RefreshTokenRecord> _refreshTokens = new();

    public Task<UserRecord?> GetUserByUsernameAsync(Guid tenantId, string username, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<UserRecord?>(null);
        }

        return Task.FromResult(_users.Values.FirstOrDefault(u =>
            u.TenantId == tenantId && string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<UserRecord?> GetUserByIdAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<UserRecord?>(null);
        }

        return Task.FromResult(_users.TryGetValue(userId, out var u) && u.TenantId == tenantId ? u : null);
    }

    public Task<IReadOnlyList<UserRecord>> ListUsersAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UserRecord>>(tenantId == Guid.Empty ? [] : _users.Values.Where(u => u.TenantId == tenantId).OrderBy(u => u.Username).ToList());

    public Task SaveUserAsync(UserRecord user, CancellationToken cancellationToken = default)
    {
        _users[user.Id] = user;
        return Task.CompletedTask;
    }

    public Task<RoleRecord?> GetRoleByCodeAsync(Guid tenantId, string code, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<RoleRecord?>(null);
        }

        return Task.FromResult(_roles.Values.FirstOrDefault(r =>
            r.TenantId == tenantId && string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<RoleRecord?> GetRoleByIdAsync(Guid tenantId, Guid roleId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<RoleRecord?>(null);
        }

        return Task.FromResult(_roles.TryGetValue(roleId, out var r) && r.TenantId == tenantId ? r : null);
    }

    public Task<IReadOnlyDictionary<Guid, RoleRecord>> GetRolesByIdsAsync(Guid tenantId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || roleIds.Count == 0)
        {
            return Task.FromResult<IReadOnlyDictionary<Guid, RoleRecord>>(new Dictionary<Guid, RoleRecord>());
        }

        var dict = new Dictionary<Guid, RoleRecord>();
        foreach (var roleId in roleIds)
        {
            if (_roles.TryGetValue(roleId, out var r) && r.TenantId == tenantId)
            {
                dict[roleId] = r;
            }
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, RoleRecord>>(dict);
    }

    public Task SaveRoleAsync(RoleRecord role, CancellationToken cancellationToken = default)
    {
        _roles[role.Id] = role;
        return Task.CompletedTask;
    }

    public Task AddScopeAssignmentAsync(UserScopeAssignment assignment, CancellationToken cancellationToken = default)
    {
        _assignments[assignment.Id] = assignment;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserScopeAssignment>> ListUserAssignmentsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<IReadOnlyList<UserScopeAssignment>>([]);
        }

        IReadOnlyList<UserScopeAssignment> list = _assignments.Values
            .Where(a => a.TenantId == tenantId && a.UserId == userId)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<DeviceSessionRecord?> GetDeviceByKeyAsync(Guid tenantId, Guid userId, string deviceKey, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<DeviceSessionRecord?>(null);
        }

        return Task.FromResult(_devices.Values.FirstOrDefault(d =>
            d.TenantId == tenantId && d.UserId == userId && string.Equals(d.DeviceKey, deviceKey, StringComparison.Ordinal)));
    }

    public Task<DeviceSessionRecord?> GetDeviceByIdAsync(Guid tenantId, Guid deviceId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return Task.FromResult<DeviceSessionRecord?>(null);
        }

        return Task.FromResult(_devices.TryGetValue(deviceId, out var d) && d.TenantId == tenantId ? d : null);
    }

    public Task<IReadOnlyList<DeviceSessionRecord>> ListDevicesAsync(Guid tenantId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DeviceSessionRecord>>(tenantId == Guid.Empty ? [] : _devices.Values.Where(d => d.TenantId == tenantId).OrderByDescending(d => d.LastSeenUtc).ToList());

    public Task SaveDeviceAsync(DeviceSessionRecord device, CancellationToken cancellationToken = default)
    {
        _devices[device.Id] = device;
        return Task.CompletedTask;
    }

    public Task AddRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default)
    {
        _refreshTokens[token.Id] = token;
        return Task.CompletedTask;
    }

    private readonly object _refreshLock = new();

    public Task<RefreshTokenRecord?> GetRefreshTokenByHashAsync(string tokenHash, Guid? tenantId = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(_refreshTokens.Values.FirstOrDefault(t =>
            (!tenantId.HasValue || t.TenantId == tenantId.Value)
            && string.Equals(t.TokenHash, tokenHash, StringComparison.Ordinal)));

    public Task<bool> TryMarkRefreshTokenUsedAsync(Guid tenantId, Guid tokenId, DateTimeOffset usedAtUtc, CancellationToken cancellationToken = default)
    {
        lock (_refreshLock)
        {
            if (!_refreshTokens.TryGetValue(tokenId, out var current)
                || current.TenantId != tenantId
                || current.UsedAtUtc.HasValue
                || current.RevokedAtUtc.HasValue)
            {
                return Task.FromResult(false);
            }

            _refreshTokens[tokenId] = current with { UsedAtUtc = usedAtUtc };
            return Task.FromResult(true);
        }
    }

    public Task UpdateRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default)
    {
        _refreshTokens[token.Id] = token;
        return Task.CompletedTask;
    }

    public Task RevokeTokenFamilyAsync(Guid tenantId, Guid familyId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        lock (_refreshLock)
        {
            foreach (var kv in _refreshTokens.Where(x => x.Value.TenantId == tenantId && x.Value.TokenFamilyId == familyId).ToArray())
            {
                if (!kv.Value.RevokedAtUtc.HasValue)
                {
                    _refreshTokens[kv.Key] = kv.Value with { RevokedAtUtc = revokedAtUtc, RevokedReason = reason };
                }
            }
        }

        return Task.CompletedTask;
    }

    public Task RevokeDeviceTokensAsync(Guid tenantId, Guid deviceId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        lock (_refreshLock)
        {
            foreach (var kv in _refreshTokens.Where(x => x.Value.TenantId == tenantId && x.Value.DeviceId == deviceId).ToArray())
            {
                if (!kv.Value.RevokedAtUtc.HasValue)
                {
                    _refreshTokens[kv.Key] = kv.Value with { RevokedAtUtc = revokedAtUtc, RevokedReason = reason };
                }
            }
        }

        return Task.CompletedTask;
    }

    public Task RevokeUserTokensAsync(Guid tenantId, Guid userId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        lock (_refreshLock)
        {
            foreach (var kv in _refreshTokens.Where(x => x.Value.TenantId == tenantId && x.Value.UserId == userId).ToArray())
            {
                if (!kv.Value.RevokedAtUtc.HasValue)
                {
                    _refreshTokens[kv.Key] = kv.Value with { RevokedAtUtc = revokedAtUtc, RevokedReason = reason };
                }
            }
        }

        return Task.CompletedTask;
    }
}
