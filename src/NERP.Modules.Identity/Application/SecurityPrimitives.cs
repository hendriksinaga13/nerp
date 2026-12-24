using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NERP.Domain.Shared;
using NERP.Modules.Identity.Domain;

namespace NERP.Modules.Identity.Application;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

/// <summary>
/// Salted PBKDF2-HMAC-SHA512 (210,000 iterations, NIST SP 800-63B compliant) with constant-time comparison.
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const int SaltBytes = 16;
    private const int KeyBytes = 32;
    private const int Iterations = 210_000;
    private const int MinIterations = 100_000;
    private const int MaxIterations = 5_000_000;

    public string HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Password cannot be empty.", nameof(password));
        }

        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, KeyBytes);
        return $"pbkdf2-sha512${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        var parts = storedHash.Split('$');
        if (parts.Length != 4
            || parts[0] != "pbkdf2-sha512"
            || !int.TryParse(parts[1], out var iterations)
            || iterations < MinIterations
            || iterations > MaxIterations)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length == 0 || expected.Length == 0)
            {
                return false;
            }

            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA512, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException or ArgumentException)
        {
            return false;
        }
    }
}

public sealed record JwtOptions(string Issuer, string Audience, string SigningSecret, int AccessTokenMinutes = 15, int RefreshTokenDays = 14);

public sealed record JwtTokenPayload(
    Guid TenantId,
    Guid UserId,
    string Username,
    Guid DeviceId,
    bool MustChangePassword,
    IReadOnlyList<string> Permissions,
    long ExpiresAtUnix);

public interface IJwtTokenService
{
    string IssueAccessToken(AuthenticatedPrincipal principal, out DateTimeOffset expiresAtUtc);
    JwtTokenPayload? ValidateAccessToken(string token);
    string GenerateOpaqueRefreshToken();
    string HashToken(string rawToken);
}

public sealed class HmacJwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly IClock _clock;
    private readonly byte[] _keyBytes;

    public HmacJwtTokenService(JwtOptions options, IClock clock)
    {
        _options = options;
        _clock = clock;
        _keyBytes = Encoding.UTF8.GetBytes(options.SigningSecret ?? string.Empty);
        if (_keyBytes.Length < 32)
        {
            throw new ArgumentException("JWT signing secret must be at least 32 bytes for HS256.", nameof(options));
        }

        if (options.AccessTokenMinutes <= 0 || options.RefreshTokenDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Token lifetimes must be positive.");
        }
    }

    public string IssueAccessToken(AuthenticatedPrincipal principal, out DateTimeOffset expiresAtUtc)
    {
        var now = _clock.UtcNow;
        expiresAtUtc = now.AddMinutes(_options.AccessTokenMinutes);

        var header = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }));
        var payloadObj = new
        {
            iss = _options.Issuer,
            aud = _options.Audience,
            sub = principal.UserId.ToString(),
            tid = principal.TenantId.ToString(),
            usr = principal.Username,
            did = principal.DeviceId.ToString(),
            mcp = principal.MustChangePassword,
            perm = principal.Permissions.OrderBy(p => p, StringComparer.Ordinal).ToArray(),
            iat = now.ToUnixTimeSeconds(),
            exp = expiresAtUtc.ToUnixTimeSeconds(),
            jti = Guid.NewGuid().ToString("N")
        };

        var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payloadObj));
        var signingInput = $"{header}.{payload}";
        var sig = ComputeHmac(signingInput);
        return $"{signingInput}.{sig}";
    }

    public JwtTokenPayload? ValidateAccessToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        var expectedSig = ComputeHmac($"{parts[0]}.{parts[1]}");
        var actualBytes = Encoding.ASCII.GetBytes(parts[2]);
        var expectedBytes = Encoding.ASCII.GetBytes(expectedSig);
        if (actualBytes.Length != expectedBytes.Length || !CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
        {
            return null;
        }

        try
        {
            var headerJson = Base64UrlDecode(parts[0]);
            using var headerDoc = JsonDocument.Parse(headerJson);
            var hRoot = headerDoc.RootElement;
            if (!hRoot.TryGetProperty("alg", out var algEl) || !string.Equals(algEl.GetString(), "HS256", StringComparison.Ordinal)
                || !hRoot.TryGetProperty("typ", out var typEl) || !string.Equals(typEl.GetString(), "JWT", StringComparison.Ordinal))
            {
                return null;
            }

            var json = Base64UrlDecode(parts[1]);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!string.Equals(root.GetProperty("iss").GetString(), _options.Issuer, StringComparison.Ordinal)
                || !string.Equals(root.GetProperty("aud").GetString(), _options.Audience, StringComparison.Ordinal))
            {
                return null;
            }

            var exp = root.GetProperty("exp").GetInt64();
            if (exp <= _clock.UtcNow.ToUnixTimeSeconds())
            {
                return null;
            }

            var tidRaw = root.GetProperty("tid").GetString();
            var subRaw = root.GetProperty("sub").GetString();
            var didRaw = root.GetProperty("did").GetString();
            var usr = root.GetProperty("usr").GetString();
            if (!Guid.TryParse(tidRaw, out var tid) || tid == Guid.Empty
                || !Guid.TryParse(subRaw, out var sub) || sub == Guid.Empty
                || !Guid.TryParse(didRaw, out var did) || did == Guid.Empty
                || string.IsNullOrWhiteSpace(usr))
            {
                return null;
            }

            var perms = root.GetProperty("perm").EnumerateArray()
                .Select(e => e.GetString() ?? string.Empty)
                .Where(s => !string.IsNullOrEmpty(s))
                .ToArray();

            return new JwtTokenPayload(
                tid,
                sub,
                usr,
                did,
                root.GetProperty("mcp").GetBoolean(),
                perms,
                exp);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    public string GenerateOpaqueRefreshToken() => Base64UrlEncode(RandomNumberGenerator.GetBytes(48));

    /// <summary>
    /// Extracts the tenant prefix from a tenant-tagged refresh token ("t_{tenantId:N}.{opaque}")
    /// so PostgreSQL fail-closed RLS can set app.current_tenant_id before querying the token row.
    /// </summary>
    public static bool TryExtractTenantIdFromRefreshToken(string? rawToken, out Guid tenantId)
    {
        tenantId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return false;
        }

        var dot = rawToken.IndexOf('.');
        if (dot <= 2 || !rawToken.StartsWith("t_", StringComparison.Ordinal))
        {
            return false;
        }

        var guidPart = rawToken.Substring(2, dot - 2);
        return Guid.TryParseExact(guidPart, "N", out tenantId) && tenantId != Guid.Empty;
    }

    public string HashToken(string rawToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(hash);
    }

    private string ComputeHmac(string data)
    {
        using var hmac = new HMACSHA256(_keyBytes);
        return Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(data)));
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            _ => padded
        };
        return Convert.FromBase64String(padded);
    }
}

public static class ScopedAuthorizationEvaluator
{
    /// <summary>
    /// Deny-by-default RBAC + hierarchical scope evaluator (Tenant -> LegalEntity -> Branch -> Warehouse).
    /// Evaluates per-assignment ScopedRoleGrants so permissions from Role A on Scope 1 can NEVER
    /// escalate to Scope 2 granted by Role B (BUG-P0-01).
    /// When requireWildcardForNullTarget is true (e.g. user/role delegation), a null target scope
    /// requires the grant itself to hold wildcard (null) scope at that level (BUG-P0-02).
    /// </summary>
    public static bool IsAuthorized(
        AuthenticatedPrincipal principal,
        string requiredPermission,
        Guid targetTenantId,
        Guid? targetLegalEntityId = null,
        Guid? targetBranchId = null,
        Guid? targetWarehouseId = null,
        bool requireWildcardForNullTarget = false)
    {
        if (principal.TenantId == Guid.Empty || principal.TenantId != targetTenantId)
        {
            return false;
        }

        if (principal.Grants is { Count: > 0 })
        {
            return principal.Grants.Any(g =>
                g.TenantId == targetTenantId
                && g.Permissions.Contains(requiredPermission)
                && ScopeMatches(g.LegalEntityId, targetLegalEntityId, requireWildcardForNullTarget)
                && ScopeMatches(g.BranchId, targetBranchId, requireWildcardForNullTarget)
                && ScopeMatches(g.WarehouseId, targetWarehouseId, requireWildcardForNullTarget));
        }

        if (!principal.Permissions.Contains(requiredPermission) || principal.Scopes.Count == 0)
        {
            return false;
        }

        return principal.Scopes.Any(s =>
            s.TenantId == targetTenantId
            && ScopeMatches(s.LegalEntityId, targetLegalEntityId, requireWildcardForNullTarget)
            && ScopeMatches(s.BranchId, targetBranchId, requireWildcardForNullTarget)
            && ScopeMatches(s.WarehouseId, targetWarehouseId, requireWildcardForNullTarget));
    }

    /// <summary>
    /// Verifies that the principal holds a single grant dominating the target scope AND containing
    /// every permission in <paramref name="requestedPermissions"/> (strict privilege-subset check).
    /// </summary>
    public static bool CanDelegatePermissions(
        AuthenticatedPrincipal principal,
        Guid targetTenantId,
        IEnumerable<string> requestedPermissions,
        Guid? targetLegalEntityId = null,
        Guid? targetBranchId = null,
        Guid? targetWarehouseId = null)
    {
        if (principal.TenantId == Guid.Empty || principal.TenantId != targetTenantId)
        {
            return false;
        }

        var required = requestedPermissions.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.Ordinal).ToArray();
        if (principal.Grants is { Count: > 0 })
        {
            return principal.Grants.Any(g =>
                g.TenantId == targetTenantId
                && g.Permissions.Contains(PermissionCodes.IamUserWrite)
                && ScopeMatches(g.LegalEntityId, targetLegalEntityId, requireWildcardForNullTarget: true)
                && ScopeMatches(g.BranchId, targetBranchId, requireWildcardForNullTarget: true)
                && ScopeMatches(g.WarehouseId, targetWarehouseId, requireWildcardForNullTarget: true)
                && required.All(p => g.Permissions.Contains(p)));
        }

        return IsAuthorized(principal, PermissionCodes.IamUserWrite, targetTenantId, targetLegalEntityId, targetBranchId, targetWarehouseId, requireWildcardForNullTarget: true)
            && required.All(p => principal.Permissions.Contains(p));
    }

    private static bool ScopeMatches(Guid? grantScopeId, Guid? targetScopeId, bool requireWildcardForNullTarget)
    {
        if (!grantScopeId.HasValue)
        {
            return true;
        }

        if (!targetScopeId.HasValue)
        {
            return !requireWildcardForNullTarget;
        }

        return grantScopeId.Value == targetScopeId.Value;
    }
}
