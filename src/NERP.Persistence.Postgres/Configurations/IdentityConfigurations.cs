using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NERP.Modules.Identity.Domain;

namespace NERP.Persistence.Postgres.Configurations;

public sealed class IamRoleRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsSystem { get; set; }
    public long Version { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class IamRolePermissionRow
{
    public Guid TenantId { get; set; }
    public Guid RoleId { get; set; }
    public string PermissionCode { get; set; } = string.Empty;
}

public sealed class IamUserRoleAssignmentRow
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? LegalEntityId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? WarehouseId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class UserRecordConfiguration : IEntityTypeConfiguration<UserRecord>
{
    public void Configure(EntityTypeBuilder<UserRecord> b)
    {
        b.ToTable("users", "iam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Username).HasColumnName("username").HasMaxLength(128).IsRequired();
        b.Property(x => x.Email).HasColumnName("email").HasMaxLength(256).IsRequired();
        b.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
        b.Property(x => x.MustChangePassword).HasColumnName("must_change_password");
        b.Property(x => x.IsActive).HasColumnName("is_active");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
        b.Property(x => x.CreatedBy).HasColumnName("created_by").HasMaxLength(128).IsRequired();
    }
}

public sealed class IamRoleRowConfiguration : IEntityTypeConfiguration<IamRoleRow>
{
    public void Configure(EntityTypeBuilder<IamRoleRow> b)
    {
        b.ToTable("roles", "iam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
        b.Property(x => x.Name).HasColumnName("name").HasMaxLength(128).IsRequired();
        b.Property(x => x.IsSystem).HasColumnName("is_system");
        b.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class IamRolePermissionRowConfiguration : IEntityTypeConfiguration<IamRolePermissionRow>
{
    public void Configure(EntityTypeBuilder<IamRolePermissionRow> b)
    {
        b.ToTable("role_permissions", "iam");
        b.HasKey(x => new { x.TenantId, x.RoleId, x.PermissionCode });
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.RoleId).HasColumnName("role_id");
        b.Property(x => x.PermissionCode).HasColumnName("permission_code").HasMaxLength(128).IsRequired();
    }
}

public sealed class IamUserRoleAssignmentRowConfiguration : IEntityTypeConfiguration<IamUserRoleAssignmentRow>
{
    public void Configure(EntityTypeBuilder<IamUserRoleAssignmentRow> b)
    {
        b.ToTable("user_role_assignments", "iam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.RoleId).HasColumnName("role_id");
        b.Property(x => x.LegalEntityId).HasColumnName("legal_entity_id");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.WarehouseId).HasColumnName("warehouse_id");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class DeviceSessionRecordConfiguration : IEntityTypeConfiguration<DeviceSessionRecord>
{
    public void Configure(EntityTypeBuilder<DeviceSessionRecord> b)
    {
        b.ToTable("devices", "iam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.DeviceKey).HasColumnName("device_key").HasMaxLength(128).IsRequired();
        b.Property(x => x.DeviceName).HasColumnName("device_name").HasMaxLength(200).IsRequired();
        b.Property(x => x.Fingerprint).HasColumnName("fingerprint").HasMaxLength(256);
        b.Property(x => x.IsRevoked).HasColumnName("is_revoked");
        b.Property(x => x.RevokedAtUtc).HasColumnName("revoked_at_utc");
        b.Property(x => x.RevokedReason).HasColumnName("revoked_reason");
        b.Property(x => x.LastSeenUtc).HasColumnName("last_seen_utc");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}

public sealed class RefreshTokenRecordConfiguration : IEntityTypeConfiguration<RefreshTokenRecord>
{
    public void Configure(EntityTypeBuilder<RefreshTokenRecord> b)
    {
        b.ToTable("refresh_tokens", "iam");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.TenantId).HasColumnName("tenant_id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.DeviceId).HasColumnName("device_id");
        b.Property(x => x.TokenFamilyId).HasColumnName("token_family_id");
        b.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        b.Property(x => x.ExpiresAtUtc).HasColumnName("expires_at_utc");
        b.Property(x => x.UsedAtUtc).HasColumnName("used_at_utc");
        b.Property(x => x.ReplacedByTokenId).HasColumnName("replaced_by_token_id");
        b.Property(x => x.RevokedAtUtc).HasColumnName("revoked_at_utc");
        b.Property(x => x.RevokedReason).HasColumnName("revoked_reason");
        b.Property(x => x.CreatedAtUtc).HasColumnName("created_at_utc");
    }
}
