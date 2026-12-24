using Microsoft.EntityFrameworkCore;
using NERP.Modules.Identity.Application;
using NERP.Modules.Identity.Domain;
using NERP.Persistence.Postgres.Configurations;

namespace NERP.Persistence.Postgres;

/// <summary>
/// Direct relational EF Core 8 + Npgsql repository for iam.* tables (Wave DB-2):
/// iam.users, iam.roles, iam.role_permissions, iam.user_role_assignments,
/// iam.devices, and FOR UPDATE row-locked iam.refresh_tokens.
/// </summary>
public sealed class PostgresIdentityRepository(IDbContextFactory<NerpPostgresDbContext> factory) : IIdentityRepository
{
    public async Task<UserRecord?> GetUserByUsernameAsync(Guid tenantId, string username, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(username)) return null;
        var norm = username.Trim().ToLowerInvariant();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IamUsers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Username.ToLower() == norm, cancellationToken);
    }

    public async Task<UserRecord?> GetUserByIdAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IamUsers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<UserRecord>> ListUsersAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IamUsers.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderBy(x => x.Username)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveUserAsync(UserRecord user, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.IamUsers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == user.TenantId && x.Id == user.Id, cancellationToken);
        if (existing is null)
        {
            db.IamUsers.Add(user);
        }
        else
        {
            db.IamUsers.Update(user);
            db.Entry(user).Property(x => x.Version).OriginalValue = existing.Version;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<RoleRecord?> GetRoleByCodeAsync(Guid tenantId, string code, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(code)) return null;
        var norm = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.IamRoles.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Code.ToUpper() == norm, cancellationToken);
        if (row is null) return null;

        var perms = await db.IamRolePermissions.AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.RoleId == row.Id)
            .Select(p => p.PermissionCode)
            .ToListAsync(cancellationToken);
        return ToRole(row, perms);
    }

    public async Task<RoleRecord?> GetRoleByIdAsync(Guid tenantId, Guid roleId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var row = await db.IamRoles.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == roleId, cancellationToken);
        if (row is null) return null;

        var perms = await db.IamRolePermissions.AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.RoleId == row.Id)
            .Select(p => p.PermissionCode)
            .ToListAsync(cancellationToken);
        return ToRole(row, perms);
    }

    public async Task<IReadOnlyDictionary<Guid, RoleRecord>> GetRolesByIdsAsync(Guid tenantId, IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || roleIds.Count == 0)
            return new Dictionary<Guid, RoleRecord>();

        var distinctIds = roleIds.Distinct().ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.IamRoles.AsNoTracking()
            .Where(x => x.TenantId == tenantId && distinctIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return new Dictionary<Guid, RoleRecord>();

        var foundIds = rows.Select(r => r.Id).ToList();
        var permRows = await db.IamRolePermissions.AsNoTracking()
            .Where(p => p.TenantId == tenantId && foundIds.Contains(p.RoleId))
            .Select(p => new { p.RoleId, p.PermissionCode })
            .ToListAsync(cancellationToken);
        var permsByRole = permRows
            .GroupBy(p => p.RoleId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.PermissionCode).ToList());

        var result = new Dictionary<Guid, RoleRecord>(rows.Count);
        foreach (var row in rows)
        {
            permsByRole.TryGetValue(row.Id, out var perms);
            result[row.Id] = ToRole(row, perms ?? Enumerable.Empty<string>());
        }
        return result;
    }

    public async Task SaveRoleAsync(RoleRecord role, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

            var existing = await db.IamRoles.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == role.TenantId && x.Id == role.Id, cancellationToken);
            var row = new IamRoleRow
            {
                Id = role.Id,
                TenantId = role.TenantId,
                Code = role.Code.Trim().ToUpperInvariant(),
                Name = role.Name,
                IsSystem = role.IsSystem,
                Version = existing is null ? 0 : existing.Version + 1,
                CreatedAtUtc = existing?.CreatedAtUtc ?? DateTimeOffset.UtcNow
            };

            if (existing is null)
            {
                db.IamRoles.Add(row);
            }
            else
            {
                db.IamRoles.Update(row);
                db.Entry(row).Property(x => x.Version).OriginalValue = existing.Version;
            }

            await db.SaveChangesAsync(cancellationToken);

            var existingPerms = await db.IamRolePermissions
                .Where(p => p.TenantId == role.TenantId && p.RoleId == role.Id)
                .ToListAsync(cancellationToken);
            if (existingPerms.Count > 0)
            {
                db.IamRolePermissions.RemoveRange(existingPerms);
                await db.SaveChangesAsync(cancellationToken);
            }

            var distinctPerms = role.Permissions
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var perm in distinctPerms)
            {
                db.IamRolePermissions.Add(new IamRolePermissionRow
                {
                    TenantId = role.TenantId,
                    RoleId = role.Id,
                    PermissionCode = perm
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        });
    }

    public async Task AddScopeAssignmentAsync(UserScopeAssignment assignment, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.IamUserRoleAssignments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == assignment.TenantId && x.Id == assignment.Id, cancellationToken);
        var row = new IamUserRoleAssignmentRow
        {
            Id = assignment.Id,
            TenantId = assignment.TenantId,
            UserId = assignment.UserId,
            RoleId = assignment.RoleId,
            LegalEntityId = assignment.LegalEntityId,
            BranchId = assignment.BranchId,
            WarehouseId = assignment.WarehouseId,
            CreatedAtUtc = existing?.CreatedAtUtc ?? DateTimeOffset.UtcNow
        };
        if (existing is null) db.IamUserRoleAssignments.Add(row);
        else db.IamUserRoleAssignments.Update(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserScopeAssignment>> ListUserAssignmentsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.IamUserRoleAssignments.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.UserId == userId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return rows.Select(r => new UserScopeAssignment(
            r.Id, r.TenantId, r.UserId, r.RoleId, r.LegalEntityId, r.BranchId, r.WarehouseId)).ToList();
    }

    public async Task<DeviceSessionRecord?> GetDeviceByKeyAsync(Guid tenantId, Guid userId, string deviceKey, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty || string.IsNullOrWhiteSpace(deviceKey)) return null;
        var norm = deviceKey.Trim();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IamDevices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId && x.DeviceKey == norm, cancellationToken);
    }

    public async Task<DeviceSessionRecord?> GetDeviceByIdAsync(Guid tenantId, Guid deviceId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return null;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IamDevices.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.Id == deviceId, cancellationToken);
    }

    public async Task<IReadOnlyList<DeviceSessionRecord>> ListDevicesAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return [];
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IamDevices.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.LastSeenUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveDeviceAsync(DeviceSessionRecord device, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var exists = await db.IamDevices.AsNoTracking()
            .AnyAsync(x => x.TenantId == device.TenantId && x.Id == device.Id, cancellationToken);
        if (!exists) db.IamDevices.Add(device);
        else db.IamDevices.Update(device);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.IamRefreshTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<RefreshTokenRecord?> GetRefreshTokenByHashAsync(string tokenHash, Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tokenHash)) return null;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var q = db.IamRefreshTokens.AsNoTracking().Where(x => x.TokenHash == tokenHash);
        if (tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            q = q.Where(x => x.TenantId == tenantId.Value);
        }
        return await q.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> TryMarkRefreshTokenUsedAsync(Guid tenantId, Guid tokenId, DateTimeOffset usedAtUtc, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return false;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

            var rows = await db.IamRefreshTokens
                .FromSqlRaw(
                    """
                    SELECT * FROM iam.refresh_tokens
                    WHERE tenant_id = {0} AND id = {1}
                    FOR UPDATE
                    """,
                    tenantId, tokenId)
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var locked = rows.FirstOrDefault();
            if (locked is null || locked.UsedAtUtc.HasValue || locked.RevokedAtUtc.HasValue)
            {
                await tx.RollbackAsync(cancellationToken);
                return false;
            }

            var updated = locked with { UsedAtUtc = usedAtUtc };
            db.IamRefreshTokens.Update(updated);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return true;
        });
    }

    public async Task UpdateRefreshTokenAsync(RefreshTokenRecord token, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.IamRefreshTokens.Update(token);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeTokenFamilyAsync(Guid tenantId, Guid familyId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.IamRefreshTokens
            .Where(t => t.TenantId == tenantId && t.TokenFamilyId == familyId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAtUtc, revokedAtUtc)
                .SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    public async Task RevokeDeviceTokensAsync(Guid tenantId, Guid deviceId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.IamRefreshTokens
            .Where(t => t.TenantId == tenantId && t.DeviceId == deviceId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAtUtc, revokedAtUtc)
                .SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    public async Task RevokeUserTokensAsync(Guid tenantId, Guid userId, string reason, DateTimeOffset revokedAtUtc, CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty) return;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.IamRefreshTokens
            .Where(t => t.TenantId == tenantId && t.UserId == userId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAtUtc, revokedAtUtc)
                .SetProperty(t => t.RevokedReason, reason), cancellationToken);
    }

    private static RoleRecord ToRole(IamRoleRow row, IEnumerable<string> permissions) =>
        new(row.Id, row.TenantId, row.Code, row.Name, row.IsSystem, new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase));
}
